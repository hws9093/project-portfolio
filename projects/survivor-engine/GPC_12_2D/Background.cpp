#include "Background.h"
#include <cmath>

void BackgroundMap::Start
(
    char const* leftTopName,
    char const* rightTopName,
    char const* leftBottomName,
    char const* rightBottomName,
    Vector<2> const& tileLength
)
{
    Names[0] = leftTopName;
    Names[1] = rightTopName;
    Names[2] = leftBottomName;
    Names[3] = rightBottomName;

    TileLength = tileLength;

    OriginX = 0;
    OriginY = 0;
    Started = true;

    Refresh();
}

void BackgroundMap::Update(Point const& focus)
{
    if (Started == false) return;

    float const width = TileLength[0];
    float const height = TileLength[1];

    int const newOriginX = FloorDiv(focus.x - width * 0.5f, width);
    int const newOriginY = FloorDiv(focus.y - height * 0.5f, height);

    if (newOriginX == OriginX && newOriginY == OriginY) return;

    OriginX = newOriginX;
    OriginY = newOriginY;

    Refresh();
}

void BackgroundMap::Render()
{
    if (Started == false) return;

    for (int i = 0; i < 4; ++i)
    {
        Tiles[i].Render();
    }
}

void BackgroundMap::End()
{
    Started = false;
}

void BackgroundMap::Refresh()
{
    float const width = TileLength[0];
    float const height = TileLength[1];

    for (int i = 0; i < 4; ++i)
    {
        int const offsetX = i % 2;
        int const offsetY = i / 2;

        int const chunkX = OriginX + offsetX;
        int const chunkY = OriginY + offsetY;

        int const patternX = PositiveMod(chunkX, 2);
        int const patternY = PositiveMod(chunkY, 2);
        int const nameIndex = patternY * 2 + patternX;

        Tiles[i].Name = Names[nameIndex];
        Tiles[i].Length = TileLength;

        Tiles[i].Location = Vector<2>
            (
                chunkX * width + width * 0.5f,
                chunkY * height + height * 0.5f
            );
    }
}

int BackgroundMap::FloorDiv(float value, float size)
{
    return (int)std::floor(value / size);
}

int BackgroundMap::PositiveMod(int value, int modulus)
{
    int const result = value % modulus;

    if (result < 0) return result + modulus;
    else           return result;
}