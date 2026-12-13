using Windows.Security.Authorization.AppCapabilityAccess;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using WinRT;

namespace Shotfy;

internal static class WindowCapture
{
    private static readonly Lazy<Task<AppCapabilityAccessStatus?>> BorderlessAccess = new(RequestBorderlessAccessAsync);

    internal static Task<AppCapabilityAccessStatus?> GetBorderlessAccessAsync() => BorderlessAccess.Value;

    private static async Task<AppCapabilityAccessStatus?> RequestBorderlessAccessAsync()
    {
        try
        {
            return await GraphicsCaptureAccess.RequestAccessAsync(GraphicsCaptureAccessKind.Borderless);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or COMException)
        {
            // The session can still use the desktop's current screenshot border policy.
            return null;
        }
    }

    public static async Task<Bitmap> CaptureAsync(nint window, CancellationToken cancellationToken)
    {
        if (!GraphicsCaptureSession.IsSupported())
            throw new InvalidOperationException("이 환경에서는 Windows 창 캡처를 사용할 수 없습니다.");

        await GetBorderlessAccessAsync().WaitAsync(cancellationToken);

        var interop = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
        Guid itemId = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        nint itemPointer = interop.CreateForWindow(window, ref itemId);
        GraphicsCaptureItem item;
        try { item = MarshalInterface<GraphicsCaptureItem>.FromAbi(itemPointer); }
        finally { Marshal.Release(itemPointer); }

        using var device = CreateDevice();
        using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(
            device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size);
        using var session = pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled = false;
        try { session.IsBorderRequired = false; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or COMException)
        {
            // Keep window capture available when Windows enforces a border.
        }
        session.StartCapture();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(4));
        try
        {
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();
                using var frame = pool.TryGetNextFrame();
                if (frame is null)
                {
                    await Task.Delay(15, timeout.Token).ConfigureAwait(false);
                    continue;
                }

                using var pixels = await SoftwareBitmap
                    .CreateCopyFromSurfaceAsync(frame.Surface, BitmapAlphaMode.Premultiplied)
                    .AsTask(timeout.Token).ConfigureAwait(false);
                var width = Math.Min(frame.ContentSize.Width, pixels.PixelWidth);
                var height = Math.Min(frame.ContentSize.Height, pixels.PixelHeight);
                byte[] buffer = new byte[checked(pixels.PixelWidth * pixels.PixelHeight * 4)];
                pixels.CopyToBuffer(buffer.AsBuffer());
                CornerCleanup.RemoveShadow(window, buffer, pixels.PixelWidth * 4, width, height);

                var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, bitmap.PixelFormat);
                try
                {
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(buffer, y * pixels.PixelWidth * 4, data.Scan0 + y * data.Stride, width * 4);
                }
                finally { bitmap.UnlockBits(data); }
                return bitmap;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("활성 창에서 캡처할 화면을 받지 못했습니다.");
        }
    }

    private static IDirect3DDevice CreateDevice()
    {
        int result = D3D11CreateDevice(0, 1, 0, 0x20, 0, 0, 7, out nint device, 0, 0);
        if (result < 0)
            result = D3D11CreateDevice(0, 5, 0, 0x20, 0, 0, 7, out device, 0, 0);
        Marshal.ThrowExceptionForHR(result);

        try
        {
            Guid dxgiId = new("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device, in dxgiId, out nint dxgiDevice));
            try
            {
                Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out nint pointer));
                try { return MarshalInterface<IDirect3DDevice>.FromAbi(pointer); }
                finally { Marshal.Release(pointer); }
            }
            finally { Marshal.Release(dxgiDevice); }
        }
        finally { Marshal.Release(device); }
    }

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        nint CreateForWindow(nint window, ref Guid iid);
    }

    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice(nint adapter, uint driverType, nint software, uint flags,
        nint featureLevels, uint featureLevelCount, uint sdkVersion, out nint device, nint featureLevel, nint context);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint device);
}
