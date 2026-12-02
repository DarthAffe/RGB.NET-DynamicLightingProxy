#include "pico/stdlib.h"
#include "hardware/flash.h"
#include "hardware/pio.h"
#include "hardware/pwm.h"
#include "hardware/sync.h"
#include "hardware/watchdog.h"
#include "ws2812.pio.h"
#include "tusb.h"

#include "lamp_array.h"
#include "usb_descriptors.h"

// A test device for the Dynamic Lighting proxy: a HID LampArray (Windows Dynamic Lighting) on a WS2812 strip.
// It's a keyboard, the first lamps sit under the keys of KEYS, so the key mapping can be checked.
// On a plain Pico the onboard LED is an additional fixed color lamp that can only be dimmed.
// While the device is autonomous it shows a slow, dim rainbow, so it's visible who has the control.

#ifndef STRIP_PIN
#define STRIP_PIN 8 // channel 1 of the PicoPi firmware
#endif

#ifndef STRIP_LAMPS
#define STRIP_LAMPS 24
#endif

#ifndef LAMP_KIND
#define LAMP_KIND LAMP_ARRAY_KIND_KEYBOARD
#endif

// keeps 24 LEDs at full white within what USB delivers
#ifndef MAX_BRIGHTNESS
#define MAX_BRIGHTNESS 64
#endif

#define COLUMNS 8
#define PITCH_UM 19000 // the distance of the keys of a keyboard

#define MIN_UPDATE_INTERVAL_US 10000
#define UPDATE_LATENCY_US 2000

#define BIT_RATE 800000
#define LED_TIME_US ((24 * 1000000) / BIT_RATE)
#define LATCH_US 300
#define AUTONOMOUS_FRAME_US 20000

// a firmware that hangs is restarted, the scratch registers 0-3 of the watchdog keep what it did across the restart
#define WATCHDOG_MS 1000
#define WATCHDOG_MAGIC 0x4C414D50 // "LAMP"
#define SCRATCH_MAGIC 0
#define SCRATCH_RESETS 1
#define SCRATCH_STAGE 2
#define SCRATCH_REPORT 3

#define STAGE_IDLE 0
#define STAGE_USB 1
#define STAGE_GET_REPORT 2
#define STAGE_SET_REPORT 3
#define STAGE_AUTONOMOUS 4
#define STAGE_SHOW 5

// the keyboard usages (page 0x07) of the keys the first lamps sit under, in lamp order.
// Next to plain letters there are the keys that move between layouts (Y and Z on QWERTZ) and the OEM and ISO keys, whose virtual key depends on the layout.
static const uint8_t KEYS[] = {
    0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, // A - J
    0x1C, 0x1D,                                                 // Y, Z
    0x2F, 0x31, 0x33, 0x34, 0x35,                               // [ \ ; ' `
    0x32, 0x64                                                  // the ISO keys: non-US # and non-US \ (between left shift and Z)
};

#define KEY_COUNT ((int)(sizeof(KEYS) / sizeof(KEYS[0])))

#ifdef PICO_DEFAULT_LED_PIN
#define ONBOARD_LAMPS 1
#else
#define ONBOARD_LAMPS 0
#endif

#define LAMPS (STRIP_LAMPS + ONBOARD_LAMPS)
#define ROWS ((STRIP_LAMPS + COLUMNS - 1) / COLUMNS)

#if LAMPS > LAMP_ARRAY_MAX_LAMPS
#error Too many lamps!
#endif

static lamp_array_lamp _lamps[LAMPS];
static lamp_array_config _config;
static lamp_array _lamp_array;
static lamp_array_color _autonomous[LAMPS];

static uint8_t _id[8];
static uint _strip_sm;
static absolute_time_t _latched_at;

//#### LAMPS ####

static void init_lamps(void)
{
    for (int i = 0; i < STRIP_LAMPS; i++)
    {
        // a shorter strip just has fewer keys
        bool bound = i < KEY_COUNT;
        _lamps[i] = (lamp_array_lamp){
            .position_x = ((i % COLUMNS) * PITCH_UM) + (PITCH_UM / 2),
            .position_y = ((i / COLUMNS) * PITCH_UM) + (PITCH_UM / 2),
            .position_z = 0,
            .purposes = bound ? LAMP_PURPOSE_CONTROL : LAMP_PURPOSE_ACCENT,
            .red_levels = 255,
            .green_levels = 255,
            .blue_levels = 255,
            .intensity_levels = 1,
            .is_programmable = true,
            .input_binding = bound ? KEYS[i] : 0};
    }

#if ONBOARD_LAMPS
    // the green LED of the Pico, below the strip
    _lamps[STRIP_LAMPS] = (lamp_array_lamp){
        .position_x = PITCH_UM / 2,
        .position_y = (ROWS * PITCH_UM) + (PITCH_UM / 2),
        .position_z = 0,
        .purposes = LAMP_PURPOSE_STATUS,
        .red_levels = 0,
        .green_levels = 255,
        .blue_levels = 0,
        .intensity_levels = 255,
        .is_programmable = false,
        .input_binding = 0};
#endif

    _config = (lamp_array_config){
        .lamps = _lamps,
        .lamp_count = LAMPS,
        .width = COLUMNS * PITCH_UM,
        .height = (ROWS + ONBOARD_LAMPS) * PITCH_UM,
        .depth = 5000,
        .kind = LAMP_KIND,
        .min_update_interval_us = MIN_UPDATE_INTERVAL_US,
        .update_latency_us = UPDATE_LATENCY_US};

    lamp_array_init(&_lamp_array, &_config);
}

//#### OUTPUT ####

static void init_output(void)
{
    uint offset = pio_add_program(pio0, &ws2812_program);
    _strip_sm = (uint)pio_claim_unused_sm(pio0, true);
    ws2812_program_init(pio0, _strip_sm, offset, STRIP_PIN, BIT_RATE, false);

#if ONBOARD_LAMPS
    gpio_set_function(PICO_DEFAULT_LED_PIN, GPIO_FUNC_PWM);
    uint slice = pwm_gpio_to_slice_num(PICO_DEFAULT_LED_PIN);
    pwm_set_wrap(slice, 255);
    pwm_set_gpio_level(PICO_DEFAULT_LED_PIN, 0);
    pwm_set_enabled(slice, true);
#endif
}

static uint8_t scale(uint8_t value, uint8_t intensity, uint8_t intensity_levels)
{
    return (uint8_t)(((uint32_t)value * intensity * MAX_BRIGHTNESS) / ((uint32_t)intensity_levels * 255));
}

static void show(const lamp_array_color *colors)
{
    // the strip takes a frame once the line stayed low long enough after it
    sleep_until(_latched_at);

    for (int i = 0; i < STRIP_LAMPS; i++)
    {
        const lamp_array_color *color = &colors[i];
        uint8_t levels = _lamps[i].intensity_levels;
        uint32_t grb = ((uint32_t)scale(color->green, color->intensity, levels) << 24)
                     | ((uint32_t)scale(color->red, color->intensity, levels) << 16)
                     | ((uint32_t)scale(color->blue, color->intensity, levels) << 8);
        pio_sm_put_blocking(pio0, _strip_sm, grb);
    }

    // the FIFO still holds up to 4 LEDs when the loop ends
    _latched_at = make_timeout_time_us((4 * LED_TIME_US) + LATCH_US);
    _lamp_array.frames_shown++;

#if ONBOARD_LAMPS
    pwm_set_gpio_level(PICO_DEFAULT_LED_PIN, colors[STRIP_LAMPS].intensity);
#endif
}

//#### AUTONOMOUS ####

static lamp_array_color hue_to_color(uint32_t hue)
{
    uint8_t position = (uint8_t)hue;
    uint8_t segment = (position < 170) ? (uint8_t)(position / 85) : 2;
    uint8_t rising = (uint8_t)((position - (segment * 85)) * 3);
    uint8_t falling = (uint8_t)(255 - rising);

    if (segment == 0) return (lamp_array_color){falling, rising, 0, 1};
    if (segment == 1) return (lamp_array_color){0, falling, rising, 1};
    return (lamp_array_color){rising, 0, falling, 1};
}

static void autonomous_frame(uint64_t now_us)
{
    uint32_t offset = (uint32_t)(now_us / 40000);
    for (int i = 0; i < STRIP_LAMPS; i++)
    {
        lamp_array_color color = hue_to_color(offset + (uint32_t)(i * 256 / STRIP_LAMPS));
        // dim, the host's colors stand out against it
        color.red /= 4;
        color.green /= 4;
        color.blue /= 4;
        _autonomous[i] = color;
    }

#if ONBOARD_LAMPS
    // breathes slowly
    uint32_t phase = (uint32_t)(now_us / 8000) % 512;
    _autonomous[STRIP_LAMPS] = (lamp_array_color){0, 0, 0, (uint8_t)((phase < 256) ? phase : 511 - phase) / 4};
#endif

    lamp_array_show_autonomous(&_lamp_array, _autonomous);
}

//#### WATCHDOG ####

static void set_stage(uint32_t stage)
{
    watchdog_hw->scratch[SCRATCH_STAGE] = stage;
}

static void init_watchdog(void)
{
    // only a restart by the timeout counts, not one asked for by picotool
    if (watchdog_enable_caused_reboot() && (watchdog_hw->scratch[SCRATCH_MAGIC] == WATCHDOG_MAGIC))
    {
        uint32_t resets = watchdog_hw->scratch[SCRATCH_RESETS] + 1;
        watchdog_hw->scratch[SCRATCH_RESETS] = resets;
        _lamp_array.resets = (uint8_t)((resets > 255) ? 255 : resets);
        _lamp_array.reset_stage = (uint8_t)watchdog_hw->scratch[SCRATCH_STAGE];
        _lamp_array.reset_report = (uint8_t)watchdog_hw->scratch[SCRATCH_REPORT];
    }
    else
    {
        watchdog_hw->scratch[SCRATCH_MAGIC] = WATCHDOG_MAGIC;
        watchdog_hw->scratch[SCRATCH_RESETS] = 0;
    }

    set_stage(STAGE_IDLE);
    watchdog_hw->scratch[SCRATCH_REPORT] = 0;

    // paused while a debugger halts the cores
    watchdog_enable(WATCHDOG_MS, true);
}

//#### USB ####

uint16_t tud_hid_get_report_cb(uint8_t itf, uint8_t report_id, hid_report_type_t report_type, uint8_t *buffer, uint16_t reqlen)
{
    (void)itf;
    if (report_type != HID_REPORT_TYPE_FEATURE) return 0;

    set_stage(STAGE_GET_REPORT);
    watchdog_hw->scratch[SCRATCH_REPORT] = report_id;
    return lamp_array_get_report(&_lamp_array, report_id, buffer, reqlen);
}

void tud_hid_set_report_cb(uint8_t itf, uint8_t report_id, hid_report_type_t report_type, uint8_t const *buffer, uint16_t bufsize)
{
    (void)itf;
    if (report_type != HID_REPORT_TYPE_FEATURE) return;

    set_stage(STAGE_SET_REPORT);
    watchdog_hw->scratch[SCRATCH_REPORT] = report_id;
    lamp_array_set_report(&_lamp_array, report_id, buffer, bufsize);
}

//#### MAIN ####

static void setup(void)
{
    uint32_t interrupts = save_and_disable_interrupts();
    flash_get_unique_id(_id);
    restore_interrupts(interrupts);
    usb_set_serial_number(_id, sizeof(_id));

    init_lamps();
    init_output();

    tusb_init();
    init_watchdog();
}

int main(void)
{
    setup();

    uint64_t next_frame = 0;
    while (true)
    {
        watchdog_update();

        set_stage(STAGE_USB);
        tud_task();

        // the strip gets a frame on every change and is refreshed in between, like the strips of the PicoPi firmware
        uint64_t now = time_us_64();
        bool refresh = now >= next_frame;
        if (refresh)
        {
            if (_lamp_array.autonomous)
            {
                set_stage(STAGE_AUTONOMOUS);
                autonomous_frame(now);
            }

            next_frame = now + AUTONOMOUS_FRAME_US;
        }

        if (lamp_array_take_changed(&_lamp_array) || refresh)
        {
            set_stage(STAGE_SHOW);
            show(_lamp_array.shown);
        }

        set_stage(STAGE_IDLE);
    }

    return 0;
}

#if CFG_TUD_HID < 1
#error The LampArray needs the HID-interface!
#endif

#if CFG_TUD_HID_EP_BUFSIZE < (LAMP_ARRAY_MULTI_UPDATE_LENGTH + 1)
#error The feature reports have to fit the buffer of the HID-interface!
#endif
