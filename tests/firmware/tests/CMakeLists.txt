# The tests of the report handling of the LampArray test firmware, built for the host under AddressSanitizer (and UndefinedBehaviorSanitizer where there is one).
# cmake -S tests/firmware/tests -B <build dir> && cmake --build <build dir> --config Debug && ctest --test-dir <build dir> -C Debug --output-on-failure
cmake_minimum_required(VERSION 3.15)
project(LampArrayTests LANGUAGES C)

# the firmware checks the length of its descriptor with _Static_assert, which needs C11
set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_C_EXTENSIONS OFF)

set(FIRMWARE_DIR "${CMAKE_CURRENT_SOURCE_DIR}/..")

add_executable(lamp_array_tests test_lamp_array.c "${FIRMWARE_DIR}/lamp_array.c")
target_include_directories(lamp_array_tests PRIVATE "${FIRMWARE_DIR}")

if(MSVC)
    # the sanitizer doesn't go with the runtime checks of debug builds
    string(REPLACE "/RTC1" "" CMAKE_C_FLAGS_DEBUG "${CMAKE_C_FLAGS_DEBUG}")
    target_compile_options(lamp_array_tests PRIVATE /W4 /WX /utf-8 /fsanitize=address /Zi)
    target_link_options(lamp_array_tests PRIVATE /INCREMENTAL:NO /DEBUG)

    # the runtime of the sanitizer lies next to the compiler, the tests need it next to them
    get_filename_component(MSVC_BIN_DIR "${CMAKE_C_COMPILER}" DIRECTORY)
    file(GLOB ASAN_RUNTIME "${MSVC_BIN_DIR}/clang_rt.asan_dynamic-*.dll")
    add_custom_command(TARGET lamp_array_tests POST_BUILD COMMAND "${CMAKE_COMMAND}" -E copy_if_different ${ASAN_RUNTIME} "$<TARGET_FILE_DIR:lamp_array_tests>")
else()
    target_compile_options(lamp_array_tests PRIVATE -Wall -Wextra -Wpedantic -Werror -g -fno-omit-frame-pointer -fsanitize=address,undefined -fno-sanitize-recover=all)
    target_link_options(lamp_array_tests PRIVATE -fsanitize=address,undefined)
endif()

enable_testing()
add_test(NAME lamp_array COMMAND lamp_array_tests)
