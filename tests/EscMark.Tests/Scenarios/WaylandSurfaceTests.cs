using EscMark.Wayland;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class WaylandSurfaceTests
{
    [Fact]
    public void OffscreenSimdCanvasBlendsClipsMirrorsAndExportsRgb24Accurately()
    {
        IWindowSurfaceFactory factory = WaylandSurfaceFactory.CreateDefault();
        using IWindowSurface surface = factory.CreateOffscreenSurface(64, 32, dpiScale: 1.5f);
        ISurfaceCanvas canvas = surface.Canvas;

        Assert.Equal(64, canvas.Width);
        Assert.Equal(32, canvas.Height);
        Assert.Equal(1.5f, surface.DpiScale);

        // Clear to a known dark blue-gray backdrop (30, 40, 50)
        canvas.Clear(new SurfaceColor(30, 40, 50, 255));

        // Scissor-clipped opaque fill should stay strictly inside [4, 12) x [4, 12)
        canvas.SetClip(new SurfaceRect(4, 4, 8, 8));
        canvas.FillRect(0, 0, 32, 32, new SurfaceColor(200, 100, 20, 255));
        canvas.SetClip(null);

        // Translucent solid fill over backdrop at (20..40, 10..20)
        canvas.FillRect(20, 10, 20, 10, new SurfaceColor(255, 0, 100, 128));

        // Create a 2x2 white alpha mask with top-left pixel opaque and bottom-right transparent,
        // then blit both unflipped and flipX+flipY mirrored to verify corner mirroring.
        SurfaceImageHandle mask = canvas.CreateRgbaImage(2, 2);
        Assert.True(mask.IsValid);
        byte[] maskBytes =
        [
            255, 255, 255, 255,   255, 255, 255, 0,
            255, 255, 255, 0,     255, 255, 255, 0,
        ];
        canvas.UpdateRgbaImage(mask, new SurfaceRect(0, 0, 2, 2), maskBytes, strideBytes: 8);
        canvas.BlitTintedRgba(mask, new SurfaceRect(0, 0, 2, 2), new SurfaceRect(48, 4, 2, 2), new SurfaceColor(10, 220, 30, 255), flipX: false, flipY: false);
        canvas.BlitTintedRgba(mask, new SurfaceRect(0, 0, 2, 2), new SurfaceRect(52, 4, 2, 2), new SurfaceColor(10, 220, 30, 255), flipX: true, flipY: true);
        canvas.DestroyImage(mask);

        // Bilinear image scaling check
        SurfaceImageHandle photo = canvas.CreateRgbaImage(2, 2);
        byte[] photoBytes =
        [
            255, 0, 0, 255,     0, 0, 255, 255,
            255, 0, 0, 255,     0, 0, 255, 255,
        ];
        canvas.UpdateRgbaImage(photo, new SurfaceRect(0, 0, 2, 2), photoBytes, strideBytes: 8);
        canvas.BlitImage(photo, new SurfaceRect(0, 0, 2, 2), new SurfaceRect(48, 16, 8, 4));
        canvas.DestroyImage(photo);

        byte[] rgb = new byte[64 * 32 * 3];
        canvas.CopyRgb24To(rgb);

        // Outside clip remains backdrop (30, 40, 50)
        AssertPixel(rgb, 64, 2, 2, 30, 40, 50);

        // Inside clip is exact opaque fill (200, 100, 20) with zero R/B channel swap
        AssertPixel(rgb, 64, 6, 6, 200, 100, 20);

        // Translucent fill: (src * 128 + dst * 127) / 255
        int expR = ((255 * 128) + (30 * 127)) / 255;
        int expG = ((0 * 128) + (40 * 127)) / 255;
        int expB = ((100 * 128) + (50 * 127)) / 255;
        AssertPixel(rgb, 64, 25, 15, (byte)expR, (byte)expG, (byte)expB);

        // Unflipped mask hit (48, 4), missed (49, 5)
        AssertPixel(rgb, 64, 48, 4, 10, 220, 30);
        AssertPixel(rgb, 64, 49, 5, 30, 40, 50);

        // Mirrored mask (flipX + flipY) hit (53, 5), missed (52, 4)
        AssertPixel(rgb, 64, 52, 4, 30, 40, 50);
        AssertPixel(rgb, 64, 53, 5, 10, 220, 30);

        // Bilinear photo left edge is red-dominant, right edge is blue-dominant
        int leftIdx = ((18 * 64) + 48) * 3;
        int rightIdx = ((18 * 64) + 55) * 3;
        Assert.True(rgb[leftIdx] > 200 && rgb[leftIdx + 2] < 60, "Left edge of bilinear image should be red.");
        Assert.True(rgb[rightIdx + 2] > 200 && rgb[rightIdx] < 60, "Right edge of bilinear image should be blue.");
    }

    [Fact]
    public void OffscreenSurfaceClipboardWakeupAndHitTestClassifierWorkCleanly()
    {
        IWindowSurfaceFactory factory = WaylandSurfaceFactory.CreateDefault();
        using IWindowSurface surface = factory.CreateOffscreenSurface(100, 100);

        surface.SetClipboardText("hello wayland");
        Assert.Equal("hello wayland", surface.GetClipboardText());

        var classifier = new StubHitTestClassifier();
        surface.SetHitTestClassifier(classifier);
        Assert.Equal(WindowHitRegion.Draggable, classifier.Classify(new SurfacePoint(50, 5), new SurfaceSize(100, 100)));
        surface.SetHitTestClassifier(null);

        surface.Wake();
        Assert.True(surface.WaitEvent(50, out WindowEvent? ev));
        Assert.IsType<WindowEvent.Wakeup>(ev);
    }

    [Fact]
    public void WaylandWindowFramePacingAndBufferReuseWorkWithoutStalling()
    {
        IWindowSurfaceFactory factory = WaylandSurfaceFactory.CreateDefault();
        if (!factory.IsWaylandAvailable
            || string.Equals(Environment.GetEnvironmentVariable("SDL_VIDEODRIVER"), "dummy", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        using IWindowSurface surface = factory.CreateWaylandWindow(new WindowOptions
        {
            Title = "EscMark.Wayland Pacing Test",
            AppId = "escmark-test",
            LogicalWidth = 400,
            LogicalHeight = 300,
        });

        Assert.False(surface.IsFramePending);

        for (int frame = 0; frame < 6; frame++)
        {
            surface.PrepareFrame();
            surface.Canvas.Clear(new SurfaceColor((byte)(30 + (frame * 15)), 40, 50, 255));
            surface.Present();
            Assert.True(surface.IsFramePending);

            long deadline = Environment.TickCount64 + 500;
            while (surface.IsFramePending && Environment.TickCount64 < deadline)
            {
                surface.WaitEvent(50, out _);
            }

            Assert.False(surface.IsFramePending);
        }
    }

    private static void AssertPixel(byte[] rgb, int width, int x, int y, byte r, byte g, byte b)
    {
        int i = ((y * width) + x) * 3;
        Assert.Equal((r, g, b), (rgb[i], rgb[i + 1], rgb[i + 2]));
    }

    private sealed class StubHitTestClassifier : IWindowHitTestClassifier
    {
        public WindowHitRegion Classify(SurfacePoint logicalPoint, SurfaceSize logicalSize)
            => logicalPoint.Y < 24 ? WindowHitRegion.Draggable : WindowHitRegion.Normal;
    }
}
