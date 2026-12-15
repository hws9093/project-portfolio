#pragma once

#include <DirectXMath.h>

class Camera
{
public:
    Camera();

    void SetPosition(float x, float y, float z);
    void SetTarget(float x, float y, float z);
    void SetRotation(float pitchRadians, float yawRadians);
    void SetOrbit(float targetX, float targetY, float targetZ, float distance, float pitchRadians, float yawRadians);
    void SetLookAt(
        const DirectX::XMFLOAT3& position,
        const DirectX::XMFLOAT3& target,
        const DirectX::XMFLOAT3& up);
    void SetLens(float fovYRadians, float aspectRatio, float nearZ, float farZ);

    void MoveForward(float distance);
    void MoveRight(float distance);
    void MoveUp(float distance);
    void Rotate(float pitchDeltaRadians, float yawDeltaRadians);
    void Zoom(float distanceDelta);

    DirectX::XMMATRIX GetViewMatrix() const;
    DirectX::XMMATRIX GetProjectionMatrix() const;

private:
    void UpdateOrbitPosition();
    DirectX::XMVECTOR GetForwardVector() const;
    DirectX::XMVECTOR GetRightVector() const;
    DirectX::XMVECTOR GetUpVector() const;

    DirectX::XMFLOAT3 m_position;
    DirectX::XMFLOAT3 m_target;
    DirectX::XMFLOAT3 m_up;
    DirectX::XMFLOAT4X4 m_projection;
    float m_pitch = 0.0f;
    float m_yaw = 0.0f;
    float m_distance = 8.0f;
};
