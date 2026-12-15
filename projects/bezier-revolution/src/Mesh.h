#pragma once

#include <DirectXMath.h>
#include <d3d11.h>
#include <wrl/client.h>

#include <cstdint>
#include <vector>

struct Vertex
{
    DirectX::XMFLOAT3 position;
    DirectX::XMFLOAT3 normal;
    DirectX::XMFLOAT4 color;
};

class Mesh
{
public:
    void Upload(ID3D11Device* device, const std::vector<Vertex>& vertices, const std::vector<std::uint32_t>& indices);
    void Clear();
    void Draw(ID3D11DeviceContext* context) const;

    std::uint32_t GetVertexCount() const { return m_vertexCount; }
    std::uint32_t GetIndexCount() const { return m_indexCount; }
    std::uint32_t GetTriangleCount() const { return m_indexCount / 3; }

private:
    Microsoft::WRL::ComPtr<ID3D11Buffer> m_vertexBuffer;
    Microsoft::WRL::ComPtr<ID3D11Buffer> m_indexBuffer;

    std::uint32_t m_vertexCount = 0;
    std::uint32_t m_indexCount = 0;
};
