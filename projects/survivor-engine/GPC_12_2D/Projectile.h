#pragma once

#include "Engine/Quadrangle.h"
#include "Engine/Physics.h"
#include "Engine/Rendering.h"

class Projectile final
{
public:
    void Start(char const* imageName, Vector<2> const& length, Point const& bodyLength);
    void Fire(Vector<2> const& location, Vector<2> const& direction, float speed, float maxDistance, float lifeTime, float damage, int penetration);
    void Update();
    void Render();
    void Hit();
    void Deactivate();

    inline bool IsActive() const { return Active; }
    inline float GetDamage() const { return Damage; }
    inline Vector<2> const& GetDirection() const { return Direction; }
    inline Engine::Physics::Component<Quadrangle>& GetBody() { return Body; }

private:
    Engine::Rendering::Image::Component Box;
    Engine::Physics::Component<Quadrangle> Body;

    Vector<2> Direction = Vector<2>{ 1.0f, 0.0f };

    bool Active = false;
    float Speed = 0.0f;
    float MaxDistance = 0.0f;
    float MovedDistance = 0.0f;
    float LifeTimer = 0.0f;
    float Damage = 0.0f;
    int Penetration = 0;
};
