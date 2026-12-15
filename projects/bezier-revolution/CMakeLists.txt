cmake_minimum_required(VERSION 3.20)

project(BezierDifferentialTube3D LANGUAGES CXX)

if(NOT WIN32)
    message(FATAL_ERROR "This project targets Win32 + DirectX 11 and must be built on Windows.")
endif()

if(POLICY CMP0141)
    cmake_policy(SET CMP0141 NEW)
    set(CMAKE_MSVC_DEBUG_INFORMATION_FORMAT "$<$<CONFIG:Debug,RelWithDebInfo>:Embedded>")
endif()

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

set(SOURCE_FILES
    src/main.cpp
    src/App.h
    src/App.cpp
    src/Window.h
    src/Window.cpp
    src/Renderer.h
    src/Renderer.cpp
    src/Camera.h
    src/Camera.cpp
    src/Mesh.h
    src/Mesh.cpp
    src/BezierRevolvedSurfaceGenerator.h
    src/BezierRevolvedSurfaceGenerator.cpp
    src/BezierTubeMeshGenerator.h
    src/BezierTubeMeshGenerator.cpp
    src/Math.h
)

set(SHADER_FILES
    shaders/BasicVS.hlsl
    shaders/BasicPS.hlsl
)

add_executable(${PROJECT_NAME} ${SOURCE_FILES} ${SHADER_FILES})

# Do not add src/ as a global include directory. On Windows, the file name
# Math.h can shadow the C runtime <math.h> because the file system is
# case-insensitive. Source files include project headers from their own folder.

target_compile_definitions(${PROJECT_NAME} PRIVATE
    UNICODE
    _UNICODE
    WIN32_LEAN_AND_MEAN
    NOMINMAX
)

target_link_libraries(${PROJECT_NAME} PRIVATE
    d3d11
    dxgi
    d3dcompiler
)

if(MSVC)
    target_compile_options(${PROJECT_NAME} PRIVATE /W4 /permissive- /EHsc $<$<CONFIG:Debug>:/Z7>)
endif()

set_source_files_properties(${SHADER_FILES} PROPERTIES VS_TOOL_OVERRIDE "None")

add_custom_command(TARGET ${PROJECT_NAME} POST_BUILD
    COMMAND ${CMAKE_COMMAND} -E copy_directory
        "${CMAKE_CURRENT_SOURCE_DIR}/shaders"
        "$<TARGET_FILE_DIR:${PROJECT_NAME}>/shaders"
)

set_property(DIRECTORY ${CMAKE_CURRENT_SOURCE_DIR} PROPERTY VS_STARTUP_PROJECT ${PROJECT_NAME})
