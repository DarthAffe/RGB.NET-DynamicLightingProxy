#include <string.h>

#include "lamp_array.h"

//#### DESCRIPTOR ####

// the example descriptor of the spec, every report is a feature report
const uint8_t lamp_array_report_descriptor[] = {
    0x05, 0x59,                   // USAGE_PAGE (LightingAndIllumination)
    0x09, 0x01,                   // USAGE (LampArray)
    0xA1, 0x01,                   // COLLECTION (Application)

    0x85, LAMP_ARRAY_REPORT_ATTRIBUTES, // REPORT_ID
    0x09, 0x02,                   //   USAGE (LampArrayAttributesReport)
    0xA1, 0x02,                   //   COLLECTION (Logical)
    0x09, 0x03,                   //     USAGE (LampCount)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00, //     LOGICAL_MAXIMUM (65535)
    0x75, 0x10,                   //     REPORT_SIZE (16)
    0x95, 0x01,                   //     REPORT_COUNT (1)
    0xB1, 0x03,                   //     FEATURE (Cnst,Var,Abs)
    0x09, 0x04,                   //     USAGE (BoundingBoxWidthInMicrometers)
    0x09, 0x05,                   //     USAGE (BoundingBoxHeightInMicrometers)
    0x09, 0x06,                   //     USAGE (BoundingBoxDepthInMicrometers)
    0x09, 0x07,                   //     USAGE (LampArrayKind)
    0x09, 0x08,                   //     USAGE (MinUpdateIntervalInMicroseconds)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x27, 0xFF, 0xFF, 0xFF, 0x7F, //     LOGICAL_MAXIMUM (2147483647)
    0x75, 0x20,                   //     REPORT_SIZE (32)
    0x95, 0x05,                   //     REPORT_COUNT (5)
    0xB1, 0x03,                   //     FEATURE (Cnst,Var,Abs)
    0xC0,                         //   END_COLLECTION

    0x85, LAMP_ARRAY_REPORT_ATTRIBUTES_REQUEST, // REPORT_ID
    0x09, 0x20,                   //   USAGE (LampAttributesRequestReport)
    0xA1, 0x02,                   //   COLLECTION (Logical)
    0x09, 0x21,                   //     USAGE (LampId)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00, //     LOGICAL_MAXIMUM (65535)
    0x75, 0x10,                   //     REPORT_SIZE (16)
    0x95, 0x01,                   //     REPORT_COUNT (1)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0xC0,                         //   END_COLLECTION

    0x85, LAMP_ARRAY_REPORT_ATTRIBUTES_RESPONSE, // REPORT_ID
    0x09, 0x22,                   //   USAGE (LampAttributesResponseReport)
    0xA1, 0x02,                   //   COLLECTION (Logical)
    0x09, 0x21,                   //     USAGE (LampId)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00, //     LOGICAL_MAXIMUM (65535)
    0x75, 0x10,                   //     REPORT_SIZE (16)
    0x95, 0x01,                   //     REPORT_COUNT (1)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0x09, 0x23,                   //     USAGE (PositionXInMicrometers)
    0x09, 0x24,                   //     USAGE (PositionYInMicrometers)
    0x09, 0x25,                   //     USAGE (PositionZInMicrometers)
    0x09, 0x27,                   //     USAGE (UpdateLatencyInMicroseconds)
    0x09, 0x26,                   //     USAGE (LampPurposes)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x27, 0xFF, 0xFF, 0xFF, 0x7F, //     LOGICAL_MAXIMUM (2147483647)
    0x75, 0x20,                   //     REPORT_SIZE (32)
    0x95, 0x05,                   //     REPORT_COUNT (5)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0x09, 0x28,                   //     USAGE (RedLevelCount)
    0x09, 0x29,                   //     USAGE (GreenLevelCount)
    0x09, 0x2A,                   //     USAGE (BlueLevelCount)
    0x09, 0x2B,                   //     USAGE (IntensityLevelCount)
    0x09, 0x2C,                   //     USAGE (IsProgrammable)
    0x09, 0x2D,                   //     USAGE (InputBinding)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x26, 0xFF, 0x00,             //     LOGICAL_MAXIMUM (255)
    0x75, 0x08,                   //     REPORT_SIZE (8)
    0x95, 0x06,                   //     REPORT_COUNT (6)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0xC0,                         //   END_COLLECTION

    0x85, LAMP_ARRAY_REPORT_MULTI_UPDATE, // REPORT_ID
    0x09, 0x50,                   //   USAGE (LampMultiUpdateReport)
    0xA1, 0x02,                   //   COLLECTION (Logical)
    0x09, 0x03,                   //     USAGE (LampCount)
    0x09, 0x55,                   //     USAGE (LampUpdateFlags)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x25, 0x08,                   //     LOGICAL_MAXIMUM (8)
    0x75, 0x08,                   //     REPORT_SIZE (8)
    0x95, 0x02,                   //     REPORT_COUNT (2)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0x09, 0x21,                   //     USAGE (LampId)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00, //     LOGICAL_MAXIMUM (65535)
    0x75, 0x10,                   //     REPORT_SIZE (16)
    0x95, 0x08,                   //     REPORT_COUNT (8)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54, // USAGE (Red/Green/Blue/IntensityUpdateChannel), once per slot
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x26, 0xFF, 0x00,             //     LOGICAL_MAXIMUM (255)
    0x75, 0x08,                   //     REPORT_SIZE (8)
    0x95, 0x20,                   //     REPORT_COUNT (32)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0xC0,                         //   END_COLLECTION

    0x85, LAMP_ARRAY_REPORT_RANGE_UPDATE, // REPORT_ID
    0x09, 0x60,                   //   USAGE (LampRangeUpdateReport)
    0xA1, 0x02,                   //   COLLECTION (Logical)
    0x09, 0x55,                   //     USAGE (LampUpdateFlags)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x25, 0x08,                   //     LOGICAL_MAXIMUM (8)
    0x75, 0x08,                   //     REPORT_SIZE (8)
    0x95, 0x01,                   //     REPORT_COUNT (1)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0x09, 0x61,                   //     USAGE (LampIdStart)
    0x09, 0x62,                   //     USAGE (LampIdEnd)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00, //     LOGICAL_MAXIMUM (65535)
    0x75, 0x10,                   //     REPORT_SIZE (16)
    0x95, 0x02,                   //     REPORT_COUNT (2)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54, // USAGE (Red/Green/Blue/IntensityUpdateChannel)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x26, 0xFF, 0x00,             //     LOGICAL_MAXIMUM (255)
    0x75, 0x08,                   //     REPORT_SIZE (8)
    0x95, 0x04,                   //     REPORT_COUNT (4)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0xC0,                         //   END_COLLECTION

    0x85, LAMP_ARRAY_REPORT_CONTROL, // REPORT_ID
    0x09, 0x70,                   //   USAGE (LampArrayControlReport)
    0xA1, 0x02,                   //   COLLECTION (Logical)
    0x09, 0x71,                   //     USAGE (AutonomousMode)
    0x15, 0x00,                   //     LOGICAL_MINIMUM (0)
    0x25, 0x01,                   //     LOGICAL_MAXIMUM (1)
    0x75, 0x08,                   //     REPORT_SIZE (8)
    0x95, 0x01,                   //     REPORT_COUNT (1)
    0xB1, 0x02,                   //     FEATURE (Data,Var,Abs)
    0xC0,                         //   END_COLLECTION

    0xC0, // END_COLLECTION

    0x06, 0x00, 0xFF,             // USAGE_PAGE (Vendor Defined)
    0x09, 0x01,                   // USAGE (1)
    0xA1, 0x01,                   // COLLECTION (Application)
    0x85, LAMP_ARRAY_REPORT_DEBUG, // REPORT_ID
    0x09, 0x02,                   //   USAGE (2)
    0x15, 0x00,                   //   LOGICAL_MINIMUM (0)
    0x26, 0xFF, 0x00,             //   LOGICAL_MAXIMUM (255)
    0x75, 0x08,                   //   REPORT_SIZE (8)
    0x95, LAMP_ARRAY_DEBUG_LENGTH, //   REPORT_COUNT
    0xB1, 0x02,                   //   FEATURE (Data,Var,Abs)
    0xC0                          // END_COLLECTION
};

_Static_assert(sizeof(lamp_array_report_descriptor) == LAMP_ARRAY_REPORT_DESCRIPTOR_LENGTH, "LAMP_ARRAY_REPORT_DESCRIPTOR_LENGTH is wrong");

//#### HELPERS ####

static void put_u16(uint8_t *buffer, uint16_t value)
{
    buffer[0] = (uint8_t)value;
    buffer[1] = (uint8_t)(value >> 8);
}

static void put_u32(uint8_t *buffer, uint32_t value)
{
    buffer[0] = (uint8_t)value;
    buffer[1] = (uint8_t)(value >> 8);
    buffer[2] = (uint8_t)(value >> 16);
    buffer[3] = (uint8_t)(value >> 24);
}

static uint16_t get_u16(const uint8_t *buffer)
{
    return (uint16_t)(buffer[0] | (buffer[1] << 8));
}

// a fixed color lamp only looks at the intensity
static bool fits(const lamp_array_lamp *lamp, const uint8_t *color)
{
    if (lamp->is_programmable && ((color[0] > lamp->red_levels) || (color[1] > lamp->green_levels) || (color[2] > lamp->blue_levels)))
        return false;

    return color[3] <= lamp->intensity_levels;
}

static void store(lamp_array *array, uint16_t lamp_id, const uint8_t *color)
{
    array->pending[lamp_id] = (lamp_array_color){color[0], color[1], color[2], color[3]};
}

// the updates before are shown all at once with the one that completes the batch
static void complete(lamp_array *array, uint8_t flags)
{
    if ((flags & LAMP_ARRAY_UPDATE_COMPLETE) == 0) return;

    memcpy(array->shown, array->pending, sizeof(array->shown));
    array->changed = true;
}

//#### REPORTS ####

static uint16_t get_attributes(const lamp_array *array, uint8_t *buffer)
{
    const lamp_array_config *config = array->config;

    put_u16(buffer, config->lamp_count);
    put_u32(buffer + 2, (uint32_t)config->width);
    put_u32(buffer + 6, (uint32_t)config->height);
    put_u32(buffer + 10, (uint32_t)config->depth);
    put_u32(buffer + 14, config->kind);
    put_u32(buffer + 18, config->min_update_interval_us);
    return LAMP_ARRAY_ATTRIBUTES_LENGTH;
}

static uint16_t get_lamp_attributes(lamp_array *array, uint8_t *buffer)
{
    const lamp_array_config *config = array->config;
    uint16_t lamp_id = array->next_lamp_id;
    const lamp_array_lamp *lamp = &config->lamps[lamp_id];

    put_u16(buffer, lamp_id);
    put_u32(buffer + 2, (uint32_t)lamp->position_x);
    put_u32(buffer + 6, (uint32_t)lamp->position_y);
    put_u32(buffer + 10, (uint32_t)lamp->position_z);
    put_u32(buffer + 14, config->update_latency_us);
    put_u32(buffer + 18, lamp->purposes);
    buffer[22] = lamp->red_levels;
    buffer[23] = lamp->green_levels;
    buffer[24] = lamp->blue_levels;
    buffer[25] = lamp->intensity_levels;
    buffer[26] = lamp->is_programmable ? 1 : 0;
    buffer[27] = lamp->input_binding;

    // the next response is about the next lamp, after the last one it starts over
    array->next_lamp_id = (uint16_t)((lamp_id + 1) % config->lamp_count);
    return LAMP_ARRAY_ATTRIBUTES_RESPONSE_LENGTH;
}

static bool request_lamp(lamp_array *array, const uint8_t *buffer, uint16_t length)
{
    if (length < LAMP_ARRAY_ATTRIBUTES_REQUEST_LENGTH) return false;

    // a lamp that doesn't exist means lamp 0
    uint16_t lamp_id = get_u16(buffer);
    array->next_lamp_id = (lamp_id < array->config->lamp_count) ? lamp_id : 0;
    return true;
}

static bool multi_update(lamp_array *array, const uint8_t *buffer, uint16_t length)
{
    if (length < LAMP_ARRAY_MULTI_UPDATE_LENGTH) return false;

    uint8_t count = buffer[0];
    uint8_t flags = buffer[1];
    const uint8_t *lamp_ids = buffer + 2;
    const uint8_t *colors = lamp_ids + (2 * LAMP_ARRAY_MULTI_UPDATE_SLOTS);

    if (count > LAMP_ARRAY_MULTI_UPDATE_SLOTS) return false;

    // the whole report is checked first, one with an error changes nothing
    for (uint8_t i = 0; i < count; i++)
    {
        uint16_t lamp_id = get_u16(lamp_ids + (2 * i));
        if (lamp_id >= array->config->lamp_count) return false;
        if (!fits(&array->config->lamps[lamp_id], colors + (4 * i))) return false;

        for (uint8_t j = 0; j < i; j++)
            if (get_u16(lamp_ids + (2 * j)) == lamp_id) return false;
    }

    if (array->autonomous)
    {
        array->ignored++;
        return true;
    }

    for (uint8_t i = 0; i < count; i++)
        store(array, get_u16(lamp_ids + (2 * i)), colors + (4 * i));

    complete(array, flags);
    return true;
}

static bool range_update(lamp_array *array, const uint8_t *buffer, uint16_t length)
{
    if (length < LAMP_ARRAY_RANGE_UPDATE_LENGTH) return false;

    uint8_t flags = buffer[0];
    uint16_t first = get_u16(buffer + 1);
    uint16_t last = get_u16(buffer + 3);
    const uint8_t *color = buffer + 5;

    if ((first > last) || (last >= array->config->lamp_count)) return false;

    for (uint32_t lamp_id = first; lamp_id <= last; lamp_id++)
        if (!fits(&array->config->lamps[lamp_id], color)) return false;

    if (array->autonomous)
    {
        array->ignored++;
        return true;
    }

    for (uint32_t lamp_id = first; lamp_id <= last; lamp_id++)
        store(array, (uint16_t)lamp_id, color);

    complete(array, flags);
    return true;
}

static bool control(lamp_array *array, const uint8_t *buffer, uint16_t length)
{
    if ((length < LAMP_ARRAY_CONTROL_LENGTH) || (buffer[0] > 1)) return false;

    // the host takes over what the device showed last, the lamps keep it until the host sets something else
    array->autonomous = buffer[0] == 1;
    return true;
}

//#### API ####

bool lamp_array_init(lamp_array *array, const lamp_array_config *config)
{
    if ((config->lamp_count == 0) || (config->lamp_count > LAMP_ARRAY_MAX_LAMPS)) return false;

    memset(array, 0, sizeof(*array));
    array->config = config;
    array->autonomous = true;
    return true;
}

// keeps the start of a report for the debug report
static void keep(uint8_t *id, uint8_t *length, uint8_t *bytes, uint8_t capacity, uint8_t report_id, const uint8_t *buffer, uint16_t buffer_length)
{
    *id = report_id;
    *length = (uint8_t)((buffer_length > 255) ? 255 : buffer_length);
    memset(bytes, 0, capacity);
    memcpy(bytes, buffer, (buffer_length < capacity) ? buffer_length : capacity);
}

// 0: get counts by report id (u16, ids 1-6), 12: set counts, 24: rejected (u16), 26: ignored (u16), 28: autonomous,
// 29: last set report (id, length, 12 bytes), 43: last rejected report (id, length, 8 bytes), 53: frames shown (u16), 55: what lamp 0 shows (RGBI),
// 59: restarts by the watchdog, 60: what the firmware did then, 61: the last report id it got before
static uint16_t get_debug(const lamp_array *array, uint8_t *buffer)
{
    memset(buffer, 0, LAMP_ARRAY_DEBUG_LENGTH);
    for (int i = 0; i < 6; i++)
    {
        put_u16(buffer + (2 * i), array->get_counts[i + 1]);
        put_u16(buffer + 12 + (2 * i), array->set_counts[i + 1]);
    }

    put_u16(buffer + 24, (uint16_t)array->rejected);
    put_u16(buffer + 26, (uint16_t)array->ignored);
    buffer[28] = array->autonomous ? 1 : 0;
    buffer[29] = array->last_set_id;
    buffer[30] = array->last_set_length;
    memcpy(buffer + 31, array->last_set, LAMP_ARRAY_DEBUG_SET_BYTES);
    buffer[43] = array->last_rejected_id;
    buffer[44] = array->last_rejected_length;
    memcpy(buffer + 45, array->last_rejected, LAMP_ARRAY_DEBUG_REJECTED_BYTES);
    put_u16(buffer + 53, array->frames_shown);
    buffer[55] = array->shown[0].red;
    buffer[56] = array->shown[0].green;
    buffer[57] = array->shown[0].blue;
    buffer[58] = array->shown[0].intensity;
    buffer[59] = array->resets;
    buffer[60] = array->reset_stage;
    buffer[61] = array->reset_report;
    return LAMP_ARRAY_DEBUG_LENGTH;
}

uint16_t lamp_array_get_report(lamp_array *array, uint8_t report_id, uint8_t *buffer, uint16_t length)
{
    if (report_id < LAMP_ARRAY_REPORT_DEBUG)
        array->get_counts[report_id]++;

    switch (report_id)
    {
    case LAMP_ARRAY_REPORT_DEBUG:
        return (length < LAMP_ARRAY_DEBUG_LENGTH) ? 0 : get_debug(array, buffer);

    case LAMP_ARRAY_REPORT_ATTRIBUTES:
        return (length < LAMP_ARRAY_ATTRIBUTES_LENGTH) ? 0 : get_attributes(array, buffer);

    case LAMP_ARRAY_REPORT_ATTRIBUTES_REQUEST:
        if (length < LAMP_ARRAY_ATTRIBUTES_REQUEST_LENGTH) return 0;
        put_u16(buffer, array->next_lamp_id);
        return LAMP_ARRAY_ATTRIBUTES_REQUEST_LENGTH;

    case LAMP_ARRAY_REPORT_ATTRIBUTES_RESPONSE:
        return (length < LAMP_ARRAY_ATTRIBUTES_RESPONSE_LENGTH) ? 0 : get_lamp_attributes(array, buffer);

    // the updates can't be read back, they come empty
    case LAMP_ARRAY_REPORT_MULTI_UPDATE:
        if (length < LAMP_ARRAY_MULTI_UPDATE_LENGTH) return 0;
        memset(buffer, 0, LAMP_ARRAY_MULTI_UPDATE_LENGTH);
        return LAMP_ARRAY_MULTI_UPDATE_LENGTH;

    case LAMP_ARRAY_REPORT_RANGE_UPDATE:
        if (length < LAMP_ARRAY_RANGE_UPDATE_LENGTH) return 0;
        memset(buffer, 0, LAMP_ARRAY_RANGE_UPDATE_LENGTH);
        return LAMP_ARRAY_RANGE_UPDATE_LENGTH;

    case LAMP_ARRAY_REPORT_CONTROL:
        if (length < LAMP_ARRAY_CONTROL_LENGTH) return 0;
        buffer[0] = array->autonomous ? 1 : 0;
        return LAMP_ARRAY_CONTROL_LENGTH;

    default:
        return 0;
    }
}

bool lamp_array_set_report(lamp_array *array, uint8_t report_id, const uint8_t *buffer, uint16_t length)
{
    bool accepted;
    switch (report_id)
    {
    case LAMP_ARRAY_REPORT_ATTRIBUTES_REQUEST:
        accepted = request_lamp(array, buffer, length);
        break;

    case LAMP_ARRAY_REPORT_MULTI_UPDATE:
        accepted = multi_update(array, buffer, length);
        break;

    case LAMP_ARRAY_REPORT_RANGE_UPDATE:
        accepted = range_update(array, buffer, length);
        break;

    case LAMP_ARRAY_REPORT_CONTROL:
        accepted = control(array, buffer, length);
        break;

    default:
        accepted = false;
        break;
    }

    if (report_id < LAMP_ARRAY_REPORT_DEBUG)
        array->set_counts[report_id]++;

    keep(&array->last_set_id, &array->last_set_length, array->last_set, LAMP_ARRAY_DEBUG_SET_BYTES, report_id, buffer, length);

    if (!accepted)
    {
        array->rejected++;
        keep(&array->last_rejected_id, &array->last_rejected_length, array->last_rejected, LAMP_ARRAY_DEBUG_REJECTED_BYTES, report_id, buffer, length);
    }

    return accepted;
}

void lamp_array_show_autonomous(lamp_array *array, const lamp_array_color *colors)
{
    if (!array->autonomous) return;

    memcpy(array->shown, colors, array->config->lamp_count * sizeof(lamp_array_color));
    memcpy(array->pending, colors, array->config->lamp_count * sizeof(lamp_array_color));
    array->changed = true;
}

bool lamp_array_take_changed(lamp_array *array)
{
    bool changed = array->changed;
    array->changed = false;
    return changed;
}
