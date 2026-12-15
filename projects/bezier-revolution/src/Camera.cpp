#include "Camera.h"

#include <algorithm>
#include <cmath>

using namespace DirectX;

Camera::Camera()
    : m_position(5.0f, 4.0f, -8.0f),
      m_target(0.0f, 0.0f, 0.0f),
      m_up(0.0f, 1.0f, 0.0f)
{
    XMStoreFloat4x4(&m_projection, XMMatrixIdentity());
}

void Camera::SetPosition(float x, float y, float z)
{
    m_position = XMFLOAT3(x, y, z);
}

void Camera::SetTarget(float x, float y, float z)
{
    m_target = XMFLOAT3(x, y, z);
}

void Camera::SetRotation(float pitchRadians, float yawRadians)
{
    m_pitch = pitchRadians;
    m_yaw = yawRadians;
    UpdateOrbitPosition();
}

void Camera::SetOrbit(float targetX, float targetY, float targetZ, float distance, float pitchRadians, float yawRadians)
{
    m_target = XMFLOAT3(targetX, targetY, targetZ);
    m_distance = std::max(distance, 1.0f);
    m_pitch = pitchRadians;
    m_yaw = yawRadians;
    m_up = XMFLOAT3(0.0f, 1.0f, 0.0f);
    UpdateOrbitPosition();
}

void Camera::SetLookAt(const XMFLOAT3& position, const XMFLOAT3& target, const XMFLOAT3& up)
{
    m_position = position;
    m_target = target;
    m_up = up;

    const XMVECTOR positionVector = XMLoadFloat3(&m_position);
    const XMVECTOR targetVector = XMLoadFloat3(&m_target);
    const XMVECTOR offset = positionVector - targetVector;
    m_distance = std::max(XMVectorGetX(XMVector3Length(offset)), 1.0f);

    const XMFLOAT3 offsetFloat(
        position.x - target.x,
        position.y - target.y,
        position.z - target.z);
    m_pitch = std::asin(std::clamp(offsetFloat.y / m_distance, -1.0f, 1.0f));
    m_yaw = std::atan2(offsetFloat.x, -offsetFloat.z);
}

void Camera::SetLens(float fovYRadians, float aspectRatio, float nearZ, float farZ)
{
    XMStoreFloat4x4(&m_projection, XMMatrixPerspectiveFovLH(fovYRadians, aspectRatio, nearZ, farZ));
}

void Camera::MoveForward(float distance)
{
    const XMVECTOR move = GetForwardVector() * distance;
    XMVECTOR position = XMLoadFloat3(&m_position) + move;
    XMVECTOR target = XMLoadFloat3(&m_target) + move;
    XMStoreFloat3(&m_position, position);
    XMStoreFloat3(&m_target, target);
}

void Camera::MoveRight(float distance)
{
    const XMVECTOR move = GetRightVector() * distance;
    XMVECTOR position = XMLoadFloat3(&m_position) + move;
    XMVECTOR target = XMLoadFloat3(&m_target) + move;
    XMStoreFloat3(&m_position, position);
    XMStoreFloat3(&m_target, target);
}

void Camera::MoveUp(float distance)
{
    const XMVECTOR move = GetUpVector() * distance;
    XMVECTOR position = XMLoadFloat3(&m_position) + move;
    XMVECTOR target = XMLoadFloat3(&m_target) + move;
    XMStoreFloat3(&m_position, position);
    XMStoreFloat3(&m_target, target);
}

void Camera::Rotate(float pitchDeltaRadians, float yawDeltaRadians)
{
    constexpr float pitchLimit = XM_PIDIV2 - 0.05f;

    m_pitch = std::clamp(m_pitch + pitchDeltaRadians, -pitchLimit, pitchLimit);
    m_yaw += yawDeltaRadians;

    if (m_yaw > XM_2PI)
    {
        m_yaw -= XM_2PI;
    }
    else if (m_yaw < -XM_2PI)
    {
        m_yaw += XM_2PI;
    }

    m_up = XMFLOAT3(0.0f, 1.0f, 0.0f);
    UpdateOrbitPosition();
}

void Camera::Zoom(float distanceDelta)
{
    m_distance = std::clamp(m_distance + distanceDelta, 2.0f, 30.0f);
    UpdateOrbitPosition();
}

XMMATRIX Camera::GetViewMatrix() const
{
    const XMVECTOR position = XMLoadFloat3(&m_position);
    const XMVECTOR target = XMLoadFloat3(&m_target);
    const XMVECTOR up = XMLoadFloat3(&m_up);
    return XMMatrixLookAtLH(position, target, up);
}

XMMATRIX Camera::GetProjectionMatrix() const
{
    return XMLoadFloat4x4(&m_projection);
}

void Camera::UpdateOrbitPosition()
{
    const float cosPitch = std::cos(m_pitch);
    const XMFLOAT3 offset(
        m_distance * std::sin(m_yaw) * cosPitch,
        m_distance * std::sin(m_pitch),
        -m_distance * std::cos(m_yaw) * cosPitch);

    m_position = XMFLOAT3(
        m_target.x + offset.x,
        m_target.y + offset.y,
        m_target.z + offset.z);
}

XMVECTOR Camera::GetForwardVector() const
{
    const XMVECTOR position = XMLoadFloat3(&m_position);
    const XMVECTOR target = XMLoadFloat3(&m_target);
    return XMVector3Normalize(target - position);
}

XMVECTOR Camera::GetRightVector() const
{
    return XMVector3Normalize(XMVector3Cross(XMLoadFloat3(&m_up), GetForwardVector()));
}

XMVECTOR Camera::GetUpVector() const
{
    return XMLoadFloat3(&m_up);
}
