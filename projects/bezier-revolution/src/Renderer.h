#pragma once

#include "Camera.h"

#include <DirectXMath.h>
#include <Windows.h>
#include <d3d11.h>
#include <wrl/client.h>

class Mesh;

class Renderer
{
public:
    bool Initialize(HWND hwnd, int width, int height);
    void Render(const Mesh& tubeMesh, const Mesh& debugLineMesh, const Camera& camera);

    ID3D11Device* GetDevice() const { return m_device.Get(); }

    void SetWireframe(bool enabled) { m_wireframeEnabled = enabled; }
    bool IsWireframe() const { return m_wireframeEnabled; }

private:
    void CreateDeviceAndSwapChain(HWND hwnd);
    void CreateRenderTargets();
    void CreateRasterizerStates();
    void CreateDepthStencilStates();
    void CreateShaders();
    void CreateConstantBuffer();

    int m_width = 0;
    int m_height = 0;
    bool m_wireframeEnabled = false;

    Microsoft::WRL::ComPtr<ID3D11Device> m_device;
    Microsoft::WRL::ComPtr<ID3D11DeviceContext> m_context;
    Microsoft::WRL::ComPtr<IDXGISwapChain> m_swapChain;

    Microsoft::WRL::ComPtr<ID3D11RenderTargetView> m_renderTargetView;
    Microsoft::WRL::ComPtr<ID3D11Texture2D> m_depthStencilBuffer;
    Microsoft::WRL::ComPtr<ID3D11DepthStencilView> m_depthStencilView;

    Microsoft::WRL::ComPtr<ID3D11VertexShader> m_vertexShader;
    Microsoft::WRL::ComPtr<ID3D11PixelShader> m_pixelShader;
    Microsoft::WRL::ComPtr<ID3D11InputLayout> m_inputLayout;
    Microsoft::WRL::ComPtr<ID3D11Buffer> m_transformConstantBuffer;

    Microsoft::WRL::ComPtr<ID3D11RasterizerState> m_solidRasterizerState;
    Microsoft::WRL::ComPtr<ID3D11RasterizerState> m_wireframeRasterizerState;
    Microsoft::WRL::ComPtr<ID3D11DepthStencilState> m_depthEnabledState;
    Microsoft::WRL::ComPtr<ID3D11DepthStencilState> m_depthDisabledState;
};
