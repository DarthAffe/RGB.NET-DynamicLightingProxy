#include <string.h>

#include "tusb.h"
#include "lamp_array.h"
#include "usb_descriptors.h"

//#### DEVICE ####

tusb_desc_device_t const desc_device =
    {
        .bLength = sizeof(tusb_desc_device_t),
        .bDescriptorType = TUSB_DESC_DEVICE,
        .bcdUSB = 0x0200,
        .bDeviceClass = 0x00,
        .bDeviceSubClass = 0x00,
        .bDeviceProtocol = 0x00,
        .bMaxPacketSize0 = CFG_TUD_ENDPOINT0_SIZE,

        // a test id of pid.codes, it's only for testing and not unique
        .idVendor = 0x1209,
        .idProduct = 0x0001,
        .bcdDevice = 0x0102, // Windows reads the descriptors again when it changes

        .iManufacturer = 0x01,
        .iProduct = 0x02,
        .iSerialNumber = 0x03,

        .bNumConfigurations = 0x01};

uint8_t const *tud_descriptor_device_cb(void)
{
    return (uint8_t const *)&desc_device;
}

//#### HID REPORT ####

uint8_t const *tud_hid_descriptor_report_cb(uint8_t itf)
{
    (void)itf;
    return lamp_array_report_descriptor;
}

//#### CONFIGURATION ####

enum
{
    ITF_NUM_HID,
    ITF_NUM_TOTAL
};

#define CONFIG_TOTAL_LEN (TUD_CONFIG_DESC_LEN + TUD_HID_DESC_LEN)

#define EPNUM_HID 0x81

uint8_t const desc_configuration[] =
    {
        // config number, interface count, string index, total length, attribute, power in mA
        TUD_CONFIG_DESCRIPTOR(1, ITF_NUM_TOTAL, 0, CONFIG_TOTAL_LEN, 0, 250),

        // the LampArray uses feature reports only, the input endpoint is there because HID needs one
        TUD_HID_DESCRIPTOR(ITF_NUM_HID, 0, HID_ITF_PROTOCOL_NONE, LAMP_ARRAY_REPORT_DESCRIPTOR_LENGTH, EPNUM_HID, CFG_TUD_HID_EP_BUFSIZE, 10),
};

uint8_t const *tud_descriptor_configuration_cb(uint8_t index)
{
    (void)index;
    return desc_configuration;
}

//#### STRINGS ####

// the unique id of the flash as hex, set once at boot
static char _serial[(2 * 8) + 1] = "0000000000000000";

static char const *string_desc_arr[] =
    {
        (const char[]){0x09, 0x04}, // 0: English (0x0409)
        "RGB.NET",                  // 1: manufacturer
        "RGB.NET LampArray test",   // 2: product
        _serial,                    // 3: serial number
};

void usb_set_serial_number(const uint8_t *id, uint8_t length)
{
    static const char HEX[] = "0123456789ABCDEF";

    if (length > 8)
        length = 8;

    for (uint8_t i = 0; i < length; i++)
    {
        _serial[2 * i] = HEX[id[i] >> 4];
        _serial[(2 * i) + 1] = HEX[id[i] & 0x0F];
    }
    _serial[2 * length] = '\0';
}

static uint16_t _desc_str[32];

uint16_t const *tud_descriptor_string_cb(uint8_t index, uint16_t langid)
{
    (void)langid;

    uint8_t chr_count;
    if (index == 0)
    {
        memcpy(&_desc_str[1], string_desc_arr[0], 2);
        chr_count = 1;
    }
    else
    {
        if (index >= (sizeof(string_desc_arr) / sizeof(string_desc_arr[0])))
            return NULL;

        const char *str = string_desc_arr[index];
        chr_count = (uint8_t)strlen(str);
        if (chr_count > 31)
            chr_count = 31;

        for (uint8_t i = 0; i < chr_count; i++)
            _desc_str[1 + i] = str[i];
    }

    // the first byte is the length (including the header), the second one the type
    _desc_str[0] = (uint16_t)((TUSB_DESC_STRING << 8) | ((2 * chr_count) + 2));
    return _desc_str;
}
