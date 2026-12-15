#include <cmath>

#include "Engine/Time.h"
#include "Projectile.h"

namespace
{
    float const Pi = 3.14159265f;

    float ToDegree(Vector<2> const& direction)
    {
        return std::atan2(direction[1], direction[0]) * 180.0f / Pi;
    }
}

void Projectile::Start(char const* imageName, Vector<2> const& length, Point const& bodyLength)
{
    Box.Name = imageName;
    Box.Length = length;

    Body.Length = bodyLength;
    Body.Center = Point{ 0.0f, 0.0f };

    Active = false;
}

void Projectile::Fire(Vector<2> const& location, Vector<2> const& direction, float speed, float maxDistance, float lifeTime, float damage, int penetration)
{
    Direction = direction;
    Speed = speed;
    MaxDistance = maxDistance;
    MovedDistance = 0.0f;
    LifeTimer = lifeTime;
    Damage = damage;
    Penetration = penetration;
    Active = true;

    Body.Center = Point{ location[0], location[1] };
    Box.Location = location;
    Box.Angle = ToDegree(Direction);
}

void Projectile::Update()
{
    if (Active == false) return;

    float const delta = Engine::Time::Get::Delta();
    float const moveDistance = Speed * delta;

    Body.Center.x += Direction[0] * moveDistance;
    Body.Center.y += Direction[1] * moveDistance;

    MovedDistance += moveDistance;
    LifeTimer -= delta;

    if (LifeTimer <= 0.0f || MovedDistance >= MaxDistance)
    {
        Deactivate();
        return;
    }

    Box.Location[0] = Body.Center.x;
    Box.Location[1] = Body.Center.y;
}

void Projectile::Render()
{
    if (Active == false) return;

    Box.Render();
}

void Projectile::Hit()
{
    if (Active == false) return;

    --Penetration;

    if (Penetration <= 0)
    {
        Deactivate();
    }
}

void Projectile::Deactivate()
{
    Active = false;
    Penetration = 0;
}
