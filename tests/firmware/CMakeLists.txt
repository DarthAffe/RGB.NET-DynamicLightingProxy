# == DO NOT EDIT THE FOLLOWING LINES for the Raspberry Pi Pico VS Code Extension to work ==
if(WIN32)
    set(USERHOME $ENV{USERPROFILE})
else()
    set(USERHOME $ENV{HOME})
endif()
set(sdkVersion 2.3.1)
set(toolchainVersion 15_2_Rel1)
set(picotoolVersion 2.3.1)
set(picoVscode ${USERHOME}/.pico-sdk/cmake/pico-vscode.cmake)
if (EXISTS ${picoVscode})
    include(${picoVscode})
endif()
# ====================================================================================
set(PICO_BOARD pico CACHE STRING "Board type")

cmake_minimum_required(VERSION 3.13)

set(CMAKE_C_STANDARD 11)
set(CMAKE_CXX_STANDARD 17)

# a LampArray test device for the proxy, see README.md
include(${CMAKE_CURRENT_LIST_DIR}/pico_sdk_import.cmake)

project(LampArray C CXX ASM)

pico_sdk_init()

add_executable(LampArray)

pico_generate_pio_header(LampArray ${CMAKE_CURRENT_LIST_DIR}/ws2812.pio)

# STRIP_PIN, STRIP_LAMPS, LAMP_KIND and MAX_BRIGHTNESS, e.g. -DLAMP_ARRAY_DEFINES="STRIP_PIN=2;STRIP_LAMPS=30"
set(LAMP_ARRAY_DEFINES "" CACHE STRING "Overrides of the defaults in LampArray.c")
target_compile_definitions(LampArray PRIVATE ${LAMP_ARRAY_DEFINES})

target_include_directories(LampArray PRIVATE ${CMAKE_CURRENT_LIST_DIR})
target_sources(LampArray PRIVATE LampArray.c lamp_array.c usb_descriptors.c)

pico_set_program_name(LampArray "RGB.NET LampArray test")
pico_set_program_version(LampArray "1.0")

pico_enable_stdio_uart(LampArray 0)
pico_enable_stdio_usb(LampArray 0)

target_link_libraries(LampArray PRIVATE pico_stdlib hardware_pio hardware_pwm hardware_flash hardware_watchdog tinyusb_device)

pico_add_extra_outputs(LampArray)
