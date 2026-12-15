cmake_minimum_required(VERSION 3.16)

project(EducationalCpuRaytracer LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

add_library(raytracer_core INTERFACE)
target_include_directories(raytracer_core INTERFACE
    ${CMAKE_CURRENT_SOURCE_DIR}/src
)

add_executable(raytracer
    src/main.cpp
)
target_link_libraries(raytracer PRIVATE raytracer_core)
set_property(DIRECTORY ${CMAKE_CURRENT_SOURCE_DIR} PROPERTY VS_STARTUP_PROJECT raytracer)
set_target_properties(raytracer PROPERTIES
    VS_DEBUGGER_WORKING_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}"
)

add_executable(raytracer_tests
    tests/test_math.cpp
)
target_link_libraries(raytracer_tests PRIVATE raytracer_core)

enable_testing()
add_test(NAME raytracer_math_tests COMMAND raytracer_tests)
