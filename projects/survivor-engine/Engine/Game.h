#pragma once

namespace Engine
{
    class Game abstract
    {
    public:
        virtual ~Game() = default;
        virtual void  Start() abstract;
        virtual void Update() abstract;
        virtual void    End() abstract;
    };
}
