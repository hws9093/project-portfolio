#include "Mesh.h"

#include <stdexcept>

namespace
{
    void ThrowIfFailed(HRESULT result, const char* message)
    {
        if (FAILED(result))
        {
            throw std::runtime_error(message);
        }
    }
}

void Mesh::Upload(ID3D11Device* device, const std::vector<Vertex>& vertices, const std::vector<std::uint32_t>& indices)
{
    if (device == nullptr)
    {
        throw std::runtime_error("Mesh::Upload failed because ID3D11Device is null.");
    }

    if (vertices.empty() || indices.empty())
    {
        Clear();
        return;
    }

    m_vertexBuffer.Reset();
    m_indexBuffer.Reset();

    m_vertexCount = static_cast<std::uint32_t>(vertices.size());
    m_indexCount = static_cast<std::uint32_t>(indices.size());

    D3D11_BUFFER_DESC vertexBufferDesc = {};
    vertexBufferDesc.Usage = D3D11_USAGE_DEFAULT;
    vertexBufferDesc.ByteWidth = static_cast<UINT>(sizeof(Vertex) * vertices.size());
    vertexBufferDesc.BindFlags = D3D11_BIND_VERTEX_BUFFER;

    D3D11_SUBRESOURCE_DATA vertexData = {};
    vertexData.pSysMem = vertices.data();

    ThrowIfFailed(
        device->CreateBuffer(&vertexBufferDesc, &vertexData, m_vertexBuffer.GetAddressOf()),
        "Failed to create vertex buffer.");

    D3D11_BUFFER_DESC indexBufferDesc = {};
    indexBufferDesc.Usage = D3D11_USAGE_DEFAULT;
    indexBufferDesc.ByteWidth = static_cast<UINT>(sizeof(std::uint32_t) * indices.size());
    indexBufferDesc.BindFlags = D3D11_BIND_INDEX_BUFFER;

    D3D11_SUBRESOURCE_DATA indexData = {};
    indexData.pSysMem = indices.data();

    ThrowIfFailed(
        device->CreateBuffer(&indexBufferDesc, &indexData, m_indexBuffer.GetAddressOf()),
        "Failed to create index buffer.");
}

void Mesh::Clear()
{
    m_vertexBuffer.Reset();
    m_indexBuffer.Reset();
    m_vertexCount = 0;
    m_indexCount = 0;
}

void Mesh::Draw(ID3D11DeviceContext* context) const
{
    if (context == nullptr || m_vertexBuffer == nullptr || m_indexBuffer == nullptr)
    {
        return;
    }

    constexpr UINT stride = sizeof(Vertex);
    constexpr UINT offset = 0;
    ID3D11Buffer* vertexBuffer = m_vertexBuffer.Get();

    context->IASetVertexBuffers(0, 1, &vertexBuffer, &stride, &offset);
    context->IASetIndexBuffer(m_indexBuffer.Get(), DXGI_FORMAT_R32_UINT, 0);
    context->DrawIndexed(m_indexCount, 0, 0);
}
