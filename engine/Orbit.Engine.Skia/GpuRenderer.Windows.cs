#if WINDOWS
using Microsoft.Graphics.Canvas;
using System.Runtime.InteropServices;
using WinRT;

namespace Orbit.Engine.Skia;

// ANGLE requires an imported texture to belong to the display's own D3D11 device.
// Create a private display on Win2D's device. Never terminate the host's display.
internal sealed unsafe partial class GpuRenderer : IWindowsTextureRenderer
{
    private nint deviceDisplay, angleDevice;
    private delegate* unmanaged[Stdcall]<nint, int> releaseDevice;

    public void Bind(CanvasRenderTarget target)
    {
        if (Environment.GetEnvironmentVariable("ORBIT_WINDOWS_TEXTURE") != "1") return;

        nint texture = 0, device = 0;
        try
        {
            var create = (delegate* unmanaged[Stdcall]<int, nint, nint, nint>)Proc("eglCreateDeviceANGLE");
            releaseDevice = (delegate* unmanaged[Stdcall]<nint, int>)Proc("eglReleaseDeviceANGLE");
            var getDisplay = (delegate* unmanaged[Stdcall]<int, nint, nint, nint>)Proc("eglGetPlatformDisplayEXT");

            texture = GetTexture(target);
            // ID3D11Texture2D inherits ID3D11DeviceChild. GetDevice returns an owned reference.
            var getDevice = (delegate* unmanaged[Stdcall]<nint, nint*, void>)(*(nint**)texture)[3];
            getDevice(texture, &device);
            if (device == 0) throw new InvalidOperationException("Win2D returned no D3D11 device");
            const int D3D11DeviceAngle = 0x33A1, PlatformDeviceExt = 0x313F;
            angleDevice = create(D3D11DeviceAngle, device, 0);
            if (angleDevice == 0) throw new InvalidOperationException("ANGLE rejected the Win2D device");
            deviceDisplay = getDisplay(PlatformDeviceExt, angleDevice, 0);
            if (deviceDisplay == 0) throw new InvalidOperationException("No ANGLE device display");
            egl = new EglContext(format.Width, format.Height, deviceDisplay: deviceDisplay, texture: texture);
        }
        catch (Exception error)
        {
            ReleaseDevice();
            Console.WriteLine($"Orbit Win2D texture unavailable, using buffer path: {error.Message}");
        }
        finally
        {
            if (texture != 0) Marshal.Release(texture);
            if (device != 0) Marshal.Release(device);
        }
    }

    private static nint Proc(string name)
    {
        var address = GlesNative.eglGetProcAddress(name);
        return address != 0 ? address : throw new NotSupportedException(name);
    }

    private static nint GetTexture(IWinRTObject bitmap)
    {
        var accessId = new Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
        var textureId = new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(bitmap.NativeObject.ThisPtr, in accessId, out var access));
        try
        {
            // IDirect3DDxgiInterfaceAccess.GetInterface, following the IUnknown slots.
            var get = (delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)(*(nint**)access)[3];
            nint texture = 0;
            Marshal.ThrowExceptionForHR(get(access, &textureId, &texture));
            return texture != 0 ? texture : throw new InvalidOperationException("No Win2D texture");
        }
        finally
        {
            Marshal.Release(access);
        }
    }

    private void ReleaseDevice()
    {
        if (deviceDisplay != 0) GlesNative.eglTerminate(deviceDisplay);
        if (angleDevice != 0) releaseDevice(angleDevice);
        deviceDisplay = angleDevice = 0;
    }
}
#endif
