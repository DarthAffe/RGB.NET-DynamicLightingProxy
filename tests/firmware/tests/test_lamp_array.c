// The tests of the LampArray of the test firmware. They run on the host under the sanitizers, see CMakeLists.txt.

#include <stdio.h>
#include <string.h>

#include "lamp_array.h"

//#### HELPERS ####

static int _failures;

#define CHECK(condition)                                                \
    do                                                                  \
    {                                                                   \
        if (!(condition))                                               \
        {                                                               \
            printf("%s:%d: %s\n", __FILE__, __LINE__, #condition);      \
            _failures++;                                                \
        }                                                               \
    } while (0)

#define LAMPS 4

// three RGB lamps and a green one that can only be dimmed
static const lamp_array_lamp LAMP_LIST[LAMPS] = {
    {9500, 9500, 0, LAMP_PURPOSE_CONTROL, 255, 255, 255, 1, true, 0x04},
    {28500, 9500, 0, LAMP_PURPOSE_CONTROL, 255, 255, 255, 1, true, 0x05},
    {47500, 9500, 0, LAMP_PURPOSE_ACCENT, 16, 16, 16, 1, true, 0},
    {9500, 28500, 0, LAMP_PURPOSE_STATUS, 0, 255, 0, 255, false, 0}};

static const lamp_array_config CONFIG = {LAMP_LIST, LAMPS, 152000, 38000, 5000, LAMP_ARRAY_KIND_KEYBOARD, 10000, 2000};

static lamp_array _array;

static void init(void)
{
    lamp_array_init(&_array, &CONFIG);
}

static void take_control(void)
{
    init();
    uint8_t off = 0;
    lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_CONTROL, &off, 1);
    lamp_array_take_changed(&_array);
}

static uint16_t get_u16(const uint8_t *buffer)
{
    return (uint16_t)(buffer[0] | (buffer[1] << 8));
}

static uint32_t get_u32(const uint8_t *buffer)
{
    return (uint32_t)buffer[0] | ((uint32_t)buffer[1] << 8) | ((uint32_t)buffer[2] << 16) | ((uint32_t)buffer[3] << 24);
}

static uint16_t lamp_attributes(void)
{
    uint8_t buffer[LAMP_ARRAY_ATTRIBUTES_RESPONSE_LENGTH];
    CHECK(lamp_array_get_report(&_array, LAMP_ARRAY_REPORT_ATTRIBUTES_RESPONSE, buffer, sizeof(buffer)) == sizeof(buffer));
    return get_u16(buffer);
}

static bool request(uint16_t lamp_id)
{
    uint8_t buffer[2] = {(uint8_t)lamp_id, (uint8_t)(lamp_id >> 8)};
    return lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_ATTRIBUTES_REQUEST, buffer, sizeof(buffer));
}

typedef struct
{
    uint16_t lamp_id;
    uint8_t red, green, blue, intensity;
} update;

static bool multi(uint8_t flags, const update *updates, uint8_t count)
{
    uint8_t report[LAMP_ARRAY_MULTI_UPDATE_LENGTH] = {0};
    report[0] = count;
    report[1] = flags;
    for (uint8_t i = 0; i < count; i++)
    {
        report[2 + (2 * i)] = (uint8_t)updates[i].lamp_id;
        report[3 + (2 * i)] = (uint8_t)(updates[i].lamp_id >> 8);
        uint8_t *color = report + 2 + (2 * LAMP_ARRAY_MULTI_UPDATE_SLOTS) + (4 * i);
        color[0] = updates[i].red;
        color[1] = updates[i].green;
        color[2] = updates[i].blue;
        color[3] = updates[i].intensity;
    }

    return lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_MULTI_UPDATE, report, sizeof(report));
}

static bool range(uint8_t flags, uint16_t first, uint16_t last, uint8_t red, uint8_t green, uint8_t blue, uint8_t intensity)
{
    uint8_t report[LAMP_ARRAY_RANGE_UPDATE_LENGTH] = {flags, (uint8_t)first, (uint8_t)(first >> 8), (uint8_t)last, (uint8_t)(last >> 8), red, green, blue, intensity};
    return lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_RANGE_UPDATE, report, sizeof(report));
}

static bool shows(uint16_t lamp_id, uint8_t red, uint8_t green, uint8_t blue, uint8_t intensity)
{
    lamp_array_color color = _array.shown[lamp_id];
    return (color.red == red) && (color.green == green) && (color.blue == blue) && (color.intensity == intensity);
}

//#### TESTS ####

static void the_descriptor_has_its_declared_length(void)
{
    // the descriptor starts with the LampArray collection and closes it
    CHECK(lamp_array_report_descriptor[0] == 0x05);
    CHECK(lamp_array_report_descriptor[1] == 0x59);
    CHECK(lamp_array_report_descriptor[LAMP_ARRAY_REPORT_DESCRIPTOR_LENGTH - 1] == 0xC0);
}

static void the_configuration_has_to_fit(void)
{
    lamp_array_config empty = CONFIG;
    empty.lamp_count = 0;
    CHECK(!lamp_array_init(&_array, &empty));

    lamp_array_config too_many = CONFIG;
    too_many.lamp_count = LAMP_ARRAY_MAX_LAMPS + 1;
    CHECK(!lamp_array_init(&_array, &too_many));

    CHECK(lamp_array_init(&_array, &CONFIG));
}

static void the_attributes_describe_the_array(void)
{
    init();

    uint8_t buffer[LAMP_ARRAY_ATTRIBUTES_LENGTH];
    CHECK(lamp_array_get_report(&_array, LAMP_ARRAY_REPORT_ATTRIBUTES, buffer, sizeof(buffer)) == LAMP_ARRAY_ATTRIBUTES_LENGTH);
    CHECK(get_u16(buffer) == LAMPS);
    CHECK(get_u32(buffer + 2) == 152000);
    CHECK(get_u32(buffer + 6) == 38000);
    CHECK(get_u32(buffer + 10) == 5000);
    CHECK(get_u32(buffer + 14) == LAMP_ARRAY_KIND_KEYBOARD);
    CHECK(get_u32(buffer + 18) == 10000);

    // a buffer that's too short gets nothing
    CHECK(lamp_array_get_report(&_array, LAMP_ARRAY_REPORT_ATTRIBUTES, buffer, LAMP_ARRAY_ATTRIBUTES_LENGTH - 1) == 0);
}

static void the_lamp_attributes_are_in_the_layout_of_the_descriptor(void)
{
    init();
    request(3);

    uint8_t buffer[LAMP_ARRAY_ATTRIBUTES_RESPONSE_LENGTH];
    CHECK(lamp_array_get_report(&_array, LAMP_ARRAY_REPORT_ATTRIBUTES_RESPONSE, buffer, sizeof(buffer)) == LAMP_ARRAY_ATTRIBUTES_RESPONSE_LENGTH);
    CHECK(get_u16(buffer) == 3);
    CHECK(get_u32(buffer + 2) == 9500);
    CHECK(get_u32(buffer + 6) == 28500);
    CHECK(get_u32(buffer + 10) == 0);
    // the latency comes before the purposes
    CHECK(get_u32(buffer + 14) == 2000);
    CHECK(get_u32(buffer + 18) == LAMP_PURPOSE_STATUS);
    CHECK(buffer[22] == 0);
    CHECK(buffer[23] == 255);
    CHECK(buffer[24] == 0);
    CHECK(buffer[25] == 255);
    CHECK(buffer[26] == 0);
    CHECK(buffer[27] == 0);
}

static void the_lamp_id_counts_up_after_each_response_and_starts_over(void)
{
    init();

    // the default is lamp 0
    for (uint16_t i = 0; i < LAMPS; i++)
        CHECK(lamp_attributes() == i);

    CHECK(lamp_attributes() == 0);

    CHECK(request(2));
    CHECK(lamp_attributes() == 2);
    CHECK(lamp_attributes() == 3);
    CHECK(lamp_attributes() == 0);
}

static void a_lamp_that_does_not_exist_means_lamp_0(void)
{
    init();
    request(2);

    CHECK(request(LAMPS));
    CHECK(lamp_attributes() == 0);
}

static void it_starts_autonomous_and_ignores_updates_then(void)
{
    init();

    uint8_t autonomous = 0;
    CHECK(lamp_array_get_report(&_array, LAMP_ARRAY_REPORT_CONTROL, &autonomous, 1) == 1);
    CHECK(autonomous == 1);

    update red = {0, 255, 0, 0, 1};
    CHECK(multi(LAMP_ARRAY_UPDATE_COMPLETE, &red, 1));
    CHECK(range(LAMP_ARRAY_UPDATE_COMPLETE, 0, 1, 255, 0, 0, 1));
    CHECK(_array.ignored == 2);
    CHECK(shows(0, 0, 0, 0, 0));
}

static void the_host_keeps_what_the_device_showed_last(void)
{
    init();

    lamp_array_color colors[LAMPS] = {{10, 20, 30, 1}, {40, 50, 60, 1}, {1, 2, 3, 1}, {0, 0, 0, 100}};
    lamp_array_show_autonomous(&_array, colors);
    CHECK(lamp_array_take_changed(&_array));
    CHECK(!lamp_array_take_changed(&_array));

    uint8_t off = 0;
    CHECK(lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_CONTROL, &off, 1));
    CHECK(shows(1, 40, 50, 60, 1));

    // the device doesn't change it anymore
    lamp_array_color black[LAMPS] = {{0, 0, 0, 0}};
    lamp_array_show_autonomous(&_array, black);
    CHECK(shows(1, 40, 50, 60, 1));
    CHECK(!lamp_array_take_changed(&_array));

    // an update changes only its lamps, the rest stays
    update red = {0, 255, 0, 0, 1};
    CHECK(multi(LAMP_ARRAY_UPDATE_COMPLETE, &red, 1));
    CHECK(shows(0, 255, 0, 0, 1));
    CHECK(shows(1, 40, 50, 60, 1));
}

static void updates_are_shown_with_the_one_that_completes_the_batch(void)
{
    take_control();

    update first[] = {{0, 255, 0, 0, 1}, {1, 0, 255, 0, 1}};
    CHECK(multi(0, first, 2));
    CHECK(range(0, 2, 2, 0, 0, 16, 1));
    CHECK(!lamp_array_take_changed(&_array));
    CHECK(shows(0, 0, 0, 0, 0));

    update last = {3, 0, 0, 0, 200};
    CHECK(multi(LAMP_ARRAY_UPDATE_COMPLETE, &last, 1));
    CHECK(lamp_array_take_changed(&_array));
    CHECK(shows(0, 255, 0, 0, 1));
    CHECK(shows(1, 0, 255, 0, 1));
    CHECK(shows(2, 0, 0, 16, 1));
    CHECK(shows(3, 0, 0, 0, 200));
}

static void slots_after_the_count_are_ignored(void)
{
    take_control();

    // the second slot names a lamp that doesn't exist, but it's after the count
    update updates[] = {{1, 1, 2, 3, 1}, {LAMPS, 255, 255, 255, 1}};
    CHECK(multi(LAMP_ARRAY_UPDATE_COMPLETE, updates, 1));
    CHECK(shows(1, 1, 2, 3, 1));
    CHECK(_array.rejected == 0);
}

static void a_multi_update_with_an_error_changes_nothing(void)
{
    take_control();

    update unknown_lamp[] = {{0, 255, 0, 0, 1}, {LAMPS, 255, 0, 0, 1}};
    CHECK(!multi(LAMP_ARRAY_UPDATE_COMPLETE, unknown_lamp, 2));

    update twice[] = {{0, 255, 0, 0, 1}, {0, 0, 255, 0, 1}};
    CHECK(!multi(LAMP_ARRAY_UPDATE_COMPLETE, twice, 2));

    // lamp 2 has 16 levels per color
    update too_bright[] = {{0, 255, 0, 0, 1}, {2, 17, 0, 0, 1}};
    CHECK(!multi(LAMP_ARRAY_UPDATE_COMPLETE, too_bright, 2));

    update too_intense = {1, 255, 0, 0, 2};
    CHECK(!multi(LAMP_ARRAY_UPDATE_COMPLETE, &too_intense, 1));

    uint8_t too_many[LAMP_ARRAY_MULTI_UPDATE_LENGTH] = {LAMP_ARRAY_MULTI_UPDATE_SLOTS + 1, LAMP_ARRAY_UPDATE_COMPLETE};
    CHECK(!lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_MULTI_UPDATE, too_many, sizeof(too_many)));

    uint8_t too_short[LAMP_ARRAY_MULTI_UPDATE_LENGTH - 1] = {0};
    CHECK(!lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_MULTI_UPDATE, too_short, sizeof(too_short)));

    CHECK(_array.rejected == 6);
    CHECK(!lamp_array_take_changed(&_array));
    CHECK(shows(0, 0, 0, 0, 0));
}

static void a_fixed_color_lamp_only_checks_the_intensity(void)
{
    take_control();

    update fixed = {3, 255, 255, 255, 255};
    CHECK(multi(LAMP_ARRAY_UPDATE_COMPLETE, &fixed, 1));
    CHECK(shows(3, 255, 255, 255, 255));
}

static void a_range_update_sets_every_lamp_in_it(void)
{
    take_control();

    // the fixed color lamp is in the range, its colors are ignored
    CHECK(range(LAMP_ARRAY_UPDATE_COMPLETE, 2, 3, 10, 0, 0, 1));
    CHECK(shows(1, 0, 0, 0, 0));
    CHECK(shows(2, 10, 0, 0, 1));
    CHECK(shows(3, 10, 0, 0, 1));
}

static void a_range_update_with_an_error_changes_nothing(void)
{
    take_control();

    CHECK(!range(LAMP_ARRAY_UPDATE_COMPLETE, 2, 1, 0, 0, 0, 1));
    CHECK(!range(LAMP_ARRAY_UPDATE_COMPLETE, 0, LAMPS, 0, 0, 0, 1));
    // lamp 2 has 16 levels per color
    CHECK(!range(LAMP_ARRAY_UPDATE_COMPLETE, 0, 3, 255, 0, 0, 1));

    CHECK(_array.rejected == 3);
    CHECK(!lamp_array_take_changed(&_array));
}

static void autonomous_mode_is_a_boolean(void)
{
    init();

    uint8_t two = 2;
    CHECK(!lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_CONTROL, &two, 1));
    CHECK(_array.autonomous);

    uint8_t off = 0;
    CHECK(lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_CONTROL, &off, 1));
    CHECK(!_array.autonomous);

    uint8_t on = 1;
    CHECK(lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_CONTROL, &on, 1));
    CHECK(_array.autonomous);
}

static void unknown_reports_are_rejected(void)
{
    init();

    uint8_t buffer[LAMP_ARRAY_MULTI_UPDATE_LENGTH] = {0};
    CHECK(lamp_array_get_report(&_array, 8, buffer, sizeof(buffer)) == 0);
    CHECK(!lamp_array_set_report(&_array, 8, buffer, sizeof(buffer)));
    // the attributes can't be written
    CHECK(!lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_ATTRIBUTES, buffer, LAMP_ARRAY_ATTRIBUTES_LENGTH));
}

static void the_debug_report_counts_the_reports(void)
{
    init();
    lamp_attributes();
    uint8_t two = 2;
    lamp_array_set_report(&_array, LAMP_ARRAY_REPORT_CONTROL, &two, 1);

    uint8_t buffer[LAMP_ARRAY_DEBUG_LENGTH];
    CHECK(lamp_array_get_report(&_array, LAMP_ARRAY_REPORT_DEBUG, buffer, sizeof(buffer)) == LAMP_ARRAY_DEBUG_LENGTH);
    CHECK(get_u16(buffer + 4) == 1);       // response read once
    CHECK(get_u16(buffer + 12 + 10) == 1); // control written once
    CHECK(get_u16(buffer + 24) == 1);      // and rejected
    CHECK(buffer[28] == 1);
    CHECK(buffer[43] == LAMP_ARRAY_REPORT_CONTROL);
    CHECK(buffer[44] == 1);
    CHECK(buffer[45] == 2);

    take_control();
    CHECK(range(LAMP_ARRAY_UPDATE_COMPLETE, 0, 1, 1, 2, 3, 1));
    CHECK(lamp_array_get_report(&_array, LAMP_ARRAY_REPORT_DEBUG, buffer, sizeof(buffer)) == LAMP_ARRAY_DEBUG_LENGTH);
    CHECK(buffer[29] == LAMP_ARRAY_REPORT_RANGE_UPDATE);
    CHECK(buffer[30] == LAMP_ARRAY_RANGE_UPDATE_LENGTH);
    CHECK(buffer[31] == LAMP_ARRAY_UPDATE_COMPLETE);
    CHECK(buffer[36] == 1);
    CHECK((buffer[55] == 1) && (buffer[56] == 2) && (buffer[57] == 3) && (buffer[58] == 1));

    // the firmware fills in the restarts
    _array.resets = 3;
    _array.reset_stage = 4;
    _array.reset_report = LAMP_ARRAY_REPORT_MULTI_UPDATE;
    CHECK(lamp_array_get_report(&_array, LAMP_ARRAY_REPORT_DEBUG, buffer, sizeof(buffer)) == LAMP_ARRAY_DEBUG_LENGTH);
    CHECK((buffer[59] == 3) && (buffer[60] == 4) && (buffer[61] == LAMP_ARRAY_REPORT_MULTI_UPDATE));
}

int main(void)
{
    the_debug_report_counts_the_reports();
    the_descriptor_has_its_declared_length();
    the_configuration_has_to_fit();
    the_attributes_describe_the_array();
    the_lamp_attributes_are_in_the_layout_of_the_descriptor();
    the_lamp_id_counts_up_after_each_response_and_starts_over();
    a_lamp_that_does_not_exist_means_lamp_0();
    it_starts_autonomous_and_ignores_updates_then();
    the_host_keeps_what_the_device_showed_last();
    updates_are_shown_with_the_one_that_completes_the_batch();
    slots_after_the_count_are_ignored();
    a_multi_update_with_an_error_changes_nothing();
    a_fixed_color_lamp_only_checks_the_intensity();
    a_range_update_sets_every_lamp_in_it();
    a_range_update_with_an_error_changes_nothing();
    autonomous_mode_is_a_boolean();
    unknown_reports_are_rejected();

    if (_failures > 0)
    {
        printf("%d check(s) failed\n", _failures);
        return 1;
    }

    printf("all checks passed\n");
    return 0;
}
