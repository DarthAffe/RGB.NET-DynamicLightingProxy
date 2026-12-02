#ifndef LAMP_ARRAY_H
#define LAMP_ARRAY_H

#include <stdbool.h>
#include <stdint.h>

// The HID LampArray of the Lighting and Illumination page (0x59), with the report layout of the example descriptor of the spec (HUTRR84).
// It doesn't need the pico-sdk, so it's tested on the host.

#define LAMP_ARRAY_REPORT_ATTRIBUTES 1
#define LAMP_ARRAY_REPORT_ATTRIBUTES_REQUEST 2
#define LAMP_ARRAY_REPORT_ATTRIBUTES_RESPONSE 3
#define LAMP_ARRAY_REPORT_MULTI_UPDATE 4
#define LAMP_ARRAY_REPORT_RANGE_UPDATE 5
#define LAMP_ARRAY_REPORT_CONTROL 6

// a vendor collection beside the LampArray, Windows doesn't lock it, so it shows what the host sent
#define LAMP_ARRAY_REPORT_DEBUG 7
#define LAMP_ARRAY_DEBUG_LENGTH 62
#define LAMP_ARRAY_DEBUG_SET_BYTES 12
#define LAMP_ARRAY_DEBUG_REJECTED_BYTES 8

// the lengths of the reports, without the report id
#define LAMP_ARRAY_ATTRIBUTES_LENGTH 22
#define LAMP_ARRAY_ATTRIBUTES_REQUEST_LENGTH 2
#define LAMP_ARRAY_ATTRIBUTES_RESPONSE_LENGTH 28
#define LAMP_ARRAY_MULTI_UPDATE_LENGTH 50
#define LAMP_ARRAY_RANGE_UPDATE_LENGTH 9
#define LAMP_ARRAY_CONTROL_LENGTH 1

#define LAMP_ARRAY_MULTI_UPDATE_SLOTS 8
#define LAMP_ARRAY_MAX_LAMPS 64

#define LAMP_ARRAY_UPDATE_COMPLETE 0x01

#define LAMP_ARRAY_KIND_UNDEFINED 0
#define LAMP_ARRAY_KIND_KEYBOARD 1
#define LAMP_ARRAY_KIND_MOUSE 2
#define LAMP_ARRAY_KIND_GAME_CONTROLLER 3
#define LAMP_ARRAY_KIND_PERIPHERAL 4
#define LAMP_ARRAY_KIND_SCENE 5
#define LAMP_ARRAY_KIND_NOTIFICATION 6
#define LAMP_ARRAY_KIND_CHASSIS 7
#define LAMP_ARRAY_KIND_WEARABLE 8
#define LAMP_ARRAY_KIND_FURNITURE 9
#define LAMP_ARRAY_KIND_ART 10

#define LAMP_PURPOSE_CONTROL 0x01
#define LAMP_PURPOSE_ACCENT 0x02
#define LAMP_PURPOSE_BRANDING 0x04
#define LAMP_PURPOSE_STATUS 0x08
#define LAMP_PURPOSE_ILLUMINATION 0x10
#define LAMP_PURPOSE_PRESENTATION 0x20

// the configuration descriptor needs the length before the descriptor is compiled, it's checked next to it
#define LAMP_ARRAY_REPORT_DESCRIPTOR_LENGTH 350

extern const uint8_t lamp_array_report_descriptor[];

typedef struct
{
    int32_t position_x; // in micrometers from the upper left of the bounding box
    int32_t position_y;
    int32_t position_z;
    uint32_t purposes;
    uint8_t red_levels;
    uint8_t green_levels;
    uint8_t blue_levels;
    uint8_t intensity_levels;
    bool is_programmable;
    uint8_t input_binding; // the keyboard usage (page 0x07) of the key the lamp is under, 0 for none
} lamp_array_lamp;

typedef struct
{
    uint8_t red;
    uint8_t green;
    uint8_t blue;
    uint8_t intensity;
} lamp_array_color;

typedef struct
{
    const lamp_array_lamp *lamps;
    uint16_t lamp_count;
    int32_t width; // the bounding box in micrometers
    int32_t height;
    int32_t depth;
    uint32_t kind;
    uint32_t min_update_interval_us;
    uint32_t update_latency_us;
} lamp_array_config;

typedef struct
{
    const lamp_array_config *config;
    uint16_t next_lamp_id; // the lamp the next attributes response is about
    bool autonomous;
    bool changed;     // shown changed since lamp_array_take_changed
    uint32_t rejected; // reports dropped because of an error
    uint32_t ignored;  // updates dropped because the device is autonomous
    uint16_t get_counts[LAMP_ARRAY_REPORT_DEBUG]; // by report id
    uint16_t set_counts[LAMP_ARRAY_REPORT_DEBUG];
    uint8_t last_set_id;
    uint8_t last_set_length;
    uint8_t last_set[LAMP_ARRAY_DEBUG_SET_BYTES];
    uint8_t last_rejected_id;
    uint8_t last_rejected_length;
    uint8_t last_rejected[LAMP_ARRAY_DEBUG_REJECTED_BYTES];
    uint16_t frames_shown; // counted by the output, for the debug report
    uint8_t resets;        // the restarts by the watchdog, set by the firmware for the debug report
    uint8_t reset_stage;   // what the firmware did when the watchdog restarted it
    uint8_t reset_report;  // the last report id it got before
    lamp_array_color pending[LAMP_ARRAY_MAX_LAMPS]; // written by the updates
    lamp_array_color shown[LAMP_ARRAY_MAX_LAMPS];   // what the lamps show
} lamp_array;

/*
 * Initializes the specified LampArray. It starts autonomous with all lamps off.
 * Returns false if the configuration has no lamps or more than LAMP_ARRAY_MAX_LAMPS.
 */
bool lamp_array_init(lamp_array *array, const lamp_array_config *config);

/*
 * Writes the specified feature report (without its id) into the buffer.
 * Returns the length written, 0 for an unknown report or a buffer that's too short.
 */
uint16_t lamp_array_get_report(lamp_array *array, uint8_t report_id, uint8_t *buffer, uint16_t length);

/*
 * Handles the specified feature report (without its id).
 * Returns false if it was dropped because of an error, a dropped report changes nothing.
 */
bool lamp_array_set_report(lamp_array *array, uint8_t report_id, const uint8_t *buffer, uint16_t length);

/*
 * Sets what the lamps show while the device is autonomous. It's kept when the host takes over, until the host sets something else.
 */
void lamp_array_show_autonomous(lamp_array *array, const lamp_array_color *colors);

/*
 * Returns true once after the shown state changed.
 */
bool lamp_array_take_changed(lamp_array *array);

#endif
