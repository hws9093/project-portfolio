#pragma once

#include "Engine/Rendering.h"
#include "Engine/Physics.h"
#include "Engine/Point.h"

class BackgroundMap final
{
public:
    void Start
    (
        char const* leftTopName,
        char const* rightTopName,
        char const* leftBottomName,
        char const* rightBottomName,
        Vector<2> const& tileLength
    );

    void Update(Point const& focus);
    void Render();
    void End();

private:
    Engine::Rendering::Image::Component Tiles[4];

    char const* Names[4] = {};

    Vector<2> TileLength;

    int OriginX = 0;
    int OriginY = 0;

    bool Started = false;

private:
    void Refresh();

    static int FloorDiv(float value, float size);
    static int PositiveMod(int value, int modulus);
};
