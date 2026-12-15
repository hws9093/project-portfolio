#include "Renderer.h"

#include "Mesh.h"

#include <d3dcompiler.h>

#include <array>
#include <stdexcept>
#include <string>
#include <vector>

using Microsoft::WRL::ComPtr;
using namespace DirectX;

namespace
{
    struct TransformConstantBuffer
    {
        XMFLOAT4X4 worldViewProjection;
        XMFLOAT4X4 world;
        XMFLOAT4 lightDirection;
    };

    void ThrowIfFailed(HRESULT result, const char* message)
    {
        if (FAILED(result))
        {
            throw std::runtime_error(message);
        }
    }

    ComPtr<ID3DBlob> CompileShaderFromCandidates(
        const std::vector<std::wstring>& paths,
        const char* entryPoint,
        const char* targetProfile)
    {
        UINT compileFlags = D3DCOMPILE_ENABLE_STRICTNESS;

#if defined(_DEBUG)
        compileFlags |= D3DCOMPILE_DEBUG | D3DCOMPILE_SKIP_OPTIMIZATION;
#endif

        std::string lastError;

        for (const std::wstring& path : paths)
        {
            ComPtr<ID3DBlob> shaderBlob;
            ComPtr<ID3DBlob> errorBlob;

            const HRESULT result = D3DCompileFromFile(
                path.c_str(),
                nullptr,
                D3D_COMPILE_STANDARD_FILE_INCLUDE,
                entryPoint,
                targetProfile,
                compileFlags,
                0,
                shaderBlob.GetAddressOf(),
                errorBlob.GetAddressOf());

            if (SUCCEEDED(result))
            {
                return shaderBlob;
            }

            if (errorBlob != nullptr)
            {
                lastError.assign(
                    static_cast<const char*>(errorBlob->GetBufferPointer()),
                    errorBlob->GetBufferSize());
            }
        }

        throw std::runtime_error("Failed to compile HLSL shader. " + lastError);
    }
}

bool Renderer::Initialize(HWND hwnd, int width, int height)
{
    m_width = width;
    m_height = height;

    CreateDeviceAndSwapChain(hwnd);
    CreateRenderTargets();
    CreateRasterizerStates();
    CreateDepthStencilStates();
    CreateShaders();
    CreateConstantBuffer();
    return true;
}

void Renderer::CreateDeviceAndSwapChain(HWND hwnd)
{
    DXGI_SWAP_CHAIN_DESC swapChainDesc = {};
    swapChainDesc.BufferCount = 1;
    swapChainDesc.BufferDesc.Width = static_cast<UINT>(m_width);
    swapChainDesc.BufferDesc.Height = static_cast<UINT>(m_height);
    swapChainDesc.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    swapChainDesc.BufferDesc.RefreshRate.Numerator = 60;
    swapChainDesc.BufferDesc.RefreshRate.Denominator = 1;
    swapChainDesc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    swapChainDesc.OutputWindow = hwnd;
    swapChainDesc.SampleDesc.Count = 1;
    swapChainDesc.SampleDesc.Quality = 0;
    swapChainDesc.Windowed = TRUE;
    swapChainDesc.SwapEffect = DXGI_SWAP_EFFECT_DISCARD;

    UINT createDeviceFlags = 0;

#if defined(_DEBUG)
    createDeviceFlags |= D3D11_CREATE_DEVICE_DEBUG;
#endif

    const std::array<D3D_FEATURE_LEVEL, 1> featureLevels = {
        D3D_FEATURE_LEVEL_11_0
    };

    D3D_FEATURE_LEVEL createdFeatureLevel = D3D_FEATURE_LEVEL_11_0;

    HRESULT result = D3D11CreateDeviceAndSwapChain(
        nullptr,
        D3D_DRIVER_TYPE_HARDWARE,
        nullptr,
        createDeviceFlags,
        featureLevels.data(),
        static_cast<UINT>(featureLevels.size()),
        D3D11_SDK_VERSION,
        &swapChainDesc,
        m_swapChain.GetAddressOf(),
        m_device.GetAddressOf(),
        &createdFeatureLevel,
        m_context.GetAddressOf());

#if defined(_DEBUG)
    if (FAILED(result) && (createDeviceFlags & D3D11_CREATE_DEVICE_DEBUG) != 0)
    {
        // Some Windows installations do not include the optional DirectX debug
        // layer. Rendering can still run, so retry without the debug flag.
        createDeviceFlags &= ~D3D11_CREATE_DEVICE_DEBUG;
        result = D3D11CreateDeviceAndSwapChain(
            nullptr,
            D3D_DRIVER_TYPE_HARDWARE,
            nullptr,
            createDeviceFlags,
            featureLevels.data(),
            static_cast<UINT>(featureLevels.size()),
            D3D11_SDK_VERSION,
            &swapChainDesc,
            m_swapChain.GetAddressOf(),
            m_device.GetAddressOf(),
            &createdFeatureLevel,
            m_context.GetAddressOf());
    }
#endif

    ThrowIfFailed(result, "Failed to create DirectX 11 device, device context, and swap chain.");
}

void Renderer::CreateRenderTargets()
{
    ComPtr<ID3D11Texture2D> backBuffer;
    ThrowIfFailed(
        m_swapChain->GetBuffer(0, IID_PPV_ARGS(backBuffer.GetAddressOf())),
        "Failed to get swap chain back buffer.");

    ThrowIfFailed(
        m_device->CreateRenderTargetView(backBuffer.Get(), nullptr, m_renderTargetView.GetAddressOf()),
        "Failed to create render target view.");

    D3D11_TEXTURE2D_DESC depthDesc = {};
    depthDesc.Width = static_cast<UINT>(m_width);
    depthDesc.Height = static_cast<UINT>(m_height);
    depthDesc.MipLevels = 1;
    depthDesc.ArraySize = 1;
    depthDesc.Format = DXGI_FORMAT_D24_UNORM_S8_UINT;
    depthDesc.SampleDesc.Count = 1;
    depthDesc.SampleDesc.Quality = 0;
    depthDesc.Usage = D3D11_USAGE_DEFAULT;
    depthDesc.BindFlags = D3D11_BIND_DEPTH_STENCIL;

    ThrowIfFailed(
        m_device->CreateTexture2D(&depthDesc, nullptr, m_depthStencilBuffer.GetAddressOf()),
        "Failed to create depth stencil buffer.");

    ThrowIfFailed(
        m_device->CreateDepthStencilView(m_depthStencilBuffer.Get(), nullptr, m_depthStencilView.GetAddressOf()),
        "Failed to create depth stencil view.");
}

void Renderer::CreateRasterizerStates()
{
    D3D11_RASTERIZER_DESC rasterizerDesc = {};
    rasterizerDesc.FillMode = D3D11_FILL_SOLID;
    rasterizerDesc.CullMode = D3D11_CULL_NONE;
    rasterizerDesc.DepthClipEnable = TRUE;

    ThrowIfFailed(
        m_device->CreateRasterizerState(&rasterizerDesc, m_solidRasterizerState.GetAddressOf()),
        "Failed to create solid rasterizer state.");

    rasterizerDesc.FillMode = D3D11_FILL_WIREFRAME;

    ThrowIfFailed(
        m_device->CreateRasterizerState(&rasterizerDesc, m_wireframeRasterizerState.GetAddressOf()),
        "Failed to create wireframe rasterizer state.");
}

void Renderer::CreateDepthStencilStates()
{
    D3D11_DEPTH_STENCIL_DESC depthDesc = {};
    depthDesc.DepthEnable = TRUE;
    depthDesc.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ALL;
    depthDesc.DepthFunc = D3D11_COMPARISON_LESS;
    depthDesc.StencilEnable = FALSE;

    ThrowIfFailed(
        m_device->CreateDepthStencilState(&depthDesc, m_depthEnabledState.GetAddressOf()),
        "Failed to create depth enabled state.");

    depthDesc.DepthEnable = FALSE;
    depthDesc.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ZERO;

    ThrowIfFailed(
        m_device->CreateDepthStencilState(&depthDesc, m_depthDisabledState.GetAddressOf()),
        "Failed to create depth disabled state.");
}

void Renderer::CreateShaders()
{
    const std::vector<std::wstring> vertexShaderPaths = {
        L"shaders/BasicVS.hlsl",
        L"../shaders/BasicVS.hlsl",
        L"../../shaders/BasicVS.hlsl"
    };

    const std::vector<std::wstring> pixelShaderPaths = {
        L"shaders/BasicPS.hlsl",
        L"../shaders/BasicPS.hlsl",
        L"../../shaders/BasicPS.hlsl"
    };

    const ComPtr<ID3DBlob> vertexShaderBlob = CompileShaderFromCandidates(vertexShaderPaths, "main", "vs_5_0");
    const ComPtr<ID3DBlob> pixelShaderBlob = CompileShaderFromCandidates(pixelShaderPaths, "main", "ps_5_0");

    ThrowIfFailed(
        m_device->CreateVertexShader(
            vertexShaderBlob->GetBufferPointer(),
            vertexShaderBlob->GetBufferSize(),
            nullptr,
            m_vertexShader.GetAddressOf()),
        "Failed to create vertex shader.");

    ThrowIfFailed(
        m_device->CreatePixelShader(
            pixelShaderBlob->GetBufferPointer(),
            pixelShaderBlob->GetBufferSize(),
            nullptr,
            m_pixelShader.GetAddressOf()),
        "Failed to create pixel shader.");

    const D3D11_INPUT_ELEMENT_DESC inputElements[] = {
        { "POSITION", 0, DXGI_FORMAT_R32G32B32_FLOAT,    0, 0,  D3D11_INPUT_PER_VERTEX_DATA, 0 },
        { "NORMAL",   0, DXGI_FORMAT_R32G32B32_FLOAT,    0, 12, D3D11_INPUT_PER_VERTEX_DATA, 0 },
        { "COLOR",    0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 24, D3D11_INPUT_PER_VERTEX_DATA, 0 }
    };

    ThrowIfFailed(
        m_device->CreateInputLayout(
            inputElements,
            static_cast<UINT>(std::size(inputElements)),
            vertexShaderBlob->GetBufferPointer(),
            vertexShaderBlob->GetBufferSize(),
            m_inputLayout.GetAddressOf()),
        "Failed to create input layout.");
}

void Renderer::CreateConstantBuffer()
{
    static_assert(sizeof(TransformConstantBuffer) % 16 == 0, "Constant buffer size must be 16-byte aligned.");

    D3D11_BUFFER_DESC bufferDesc = {};
    bufferDesc.Usage = D3D11_USAGE_DEFAULT;
    bufferDesc.ByteWidth = sizeof(TransformConstantBuffer);
    bufferDesc.BindFlags = D3D11_BIND_CONSTANT_BUFFER;

    ThrowIfFailed(
        m_device->CreateBuffer(&bufferDesc, nullptr, m_transformConstantBuffer.GetAddressOf()),
        "Failed to create transform constant buffer.");
}

void Renderer::Render(const Mesh& tubeMesh, const Mesh& debugLineMesh, const Camera& camera)
{
    const float clearColor[] = { 0.025f, 0.03f, 0.04f, 1.0f };

    m_context->OMSetRenderTargets(1, m_renderTargetView.GetAddressOf(), m_depthStencilView.Get());
    m_context->ClearRenderTargetView(m_renderTargetView.Get(), clearColor);
    m_context->ClearDepthStencilView(m_depthStencilView.Get(), D3D11_CLEAR_DEPTH | D3D11_CLEAR_STENCIL, 1.0f, 0);

    D3D11_VIEWPORT viewport = {};
    viewport.TopLeftX = 0.0f;
    viewport.TopLeftY = 0.0f;
    viewport.Width = static_cast<float>(m_width);
    viewport.Height = static_cast<float>(m_height);
    viewport.MinDepth = 0.0f;
    viewport.MaxDepth = 1.0f;
    m_context->RSSetViewports(1, &viewport);
    m_context->IASetInputLayout(m_inputLayout.Get());

    m_context->VSSetShader(m_vertexShader.Get(), nullptr, 0);
    m_context->PSSetShader(m_pixelShader.Get(), nullptr, 0);

    const XMMATRIX world = XMMatrixIdentity();
    const XMMATRIX view = camera.GetViewMatrix();
    const XMMATRIX projection = camera.GetProjectionMatrix();

    TransformConstantBuffer transformData = {};
    XMStoreFloat4x4(&transformData.worldViewProjection, world * view * projection);
    XMStoreFloat4x4(&transformData.world, world);
    transformData.lightDirection = XMFLOAT4(-0.35f, 0.75f, -0.55f, 0.0f);

    m_context->UpdateSubresource(m_transformConstantBuffer.Get(), 0, nullptr, &transformData, 0, 0);

    ID3D11Buffer* constantBuffer = m_transformConstantBuffer.Get();
    m_context->VSSetConstantBuffers(0, 1, &constantBuffer);
    m_context->PSSetConstantBuffers(0, 1, &constantBuffer);

    m_context->OMSetDepthStencilState(m_depthEnabledState.Get(), 0);
    m_context->RSSetState(m_wireframeEnabled ? m_wireframeRasterizerState.Get() : m_solidRasterizerState.Get());
    m_context->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    tubeMesh.Draw(m_context.Get());

    // Debug geometry explains the math, so draw it after the tube and without
    // depth testing. The center curve remains visible even though it is inside
    // the tube surface.
    m_context->OMSetDepthStencilState(m_depthDisabledState.Get(), 0);
    m_context->RSSetState(m_solidRasterizerState.Get());
    m_context->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_LINELIST);
    debugLineMesh.Draw(m_context.Get());

    m_swapChain->Present(1, 0);
}
