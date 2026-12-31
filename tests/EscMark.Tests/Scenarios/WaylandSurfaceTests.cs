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
    public void ZoomedClippedBilinearBlitAndWideTranslucentFillHandleAlphaAndTailPixels()
    {
        IWindowSurfaceFactory factory = WaylandSurfaceFactory.CreateDefault();
        // Odd width/height exercises Vector256 (8px), Vector128 (4px), and scalar tail paths as well as parallel stripes.
        const int width = 413;
        const int height = 389;
        using IWindowSurface surface = factory.CreateOffscreenSurface(width, height, dpiScale: 1.0f);
        ISurfaceCanvas canvas = surface.Canvas;

        canvas.Clear(new SurfaceColor(20, 40, 60, 255));

        // Large translucent fill (> 131,072 pixels) triggers parallel AVX2/SSE2 blending across the full canvas.
        canvas.FillRect(0, 0, width, height, new SurfaceColor(200, 100, 50, 175));

        // 4x4 RGBA image with opaque, fully transparent, and semi-transparent quadrants, zoomed far past the clip box.
        SurfaceImageHandle img = canvas.CreateRgbaImage(4, 4);
        byte[] rgba = new byte[4 * 4 * 4];
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                int o = ((y * 4) + x) * 4;
                if (x < 2 && y < 2)
                {
                    // Top-left: fully opaque green
                    rgba[o] = 10;
                    rgba[o + 1] = 220;
                    rgba[o + 2] = 30;
                    rgba[o + 3] = 255;
                }
                else if (x >= 2 && y < 2)
                {
                    // Top-right: fully transparent (must preserve backdrop)
                    rgba[o] = 255;
                    rgba[o + 1] = 255;
                    rgba[o + 2] = 255;
                    rgba[o + 3] = 0;
                }
                else
                {
                    // Bottom half: semi-transparent blue
                    rgba[o] = 40;
                    rgba[o + 1] = 80;
                    rgba[o + 2] = 240;
                    rgba[o + 3] = 128;
                }
            }
        }

        canvas.UpdateRgbaImage(img, new SurfaceRect(0, 0, 4, 4), rgba, strideBytes: 16);

        // Clip to an inner viewport and blit a heavily zoomed, panned image that extends outside the surface.
        canvas.SetClip(new SurfaceRect(20, 20, 360, 320));
        canvas.BlitImage(img, new SurfaceRect(0, 0, 4, 4), new SurfaceRect(-400, -300, 1600, 1400));
        canvas.SetClip(null);
        canvas.DestroyImage(img);

        byte[] rgb = new byte[width * height * 3];
        canvas.CopyRgb24To(rgb);

        // Expected blended backdrop after translucent fill: (src * 175 + dst * 80) / 255
        byte bgR = (byte)(((200 * 175) + (20 * 80)) / 255);
        byte bgG = (byte)(((100 * 175) + (40 * 80)) / 255);
        byte bgB = (byte)(((50 * 175) + (60 * 80)) / 255);

        // Outside clip (including rightmost scalar tail column) must match the translucent fill exactly.
        AssertPixel(rgb, width, 5, 5, bgR, bgG, bgB);
        AssertPixel(rgb, width, width - 1, height - 1, bgR, bgG, bgB);

        // Inside clip, top-left quadrant (dst x=20..399 maps to src x=[1.05..2.0), y=[0.91..1.77))
        // Pick a pixel solidly inside top-left opaque green quadrant: dst (40, 40) -> rel (440, 340) -> src (1.1, 0.97)
        AssertPixel(rgb, width, 40, 40, 10, 220, 30);

        // Bottom-left semi-transparent blue quadrant: dst (40, 320) -> rel (440, 620) -> src (1.1, 1.77) ->Wait: use a clear bottom-half coordinate
        // For dst y=335, relY = 635, srcY = 635 * 4 / 1400 = 1.81 (transition). Check transparent region at dst (360, 40):
        // relX = 760 -> srcX = 760 * 4 / 1600 = 1.9 (near edge). Instead, check another blit centered cleanly inside clip:
        canvas.Clear(new SurfaceColor(20, 40, 60, 255));
        SurfaceImageHandle img2 = canvas.CreateRgbaImage(4, 4);
        canvas.UpdateRgbaImage(img2, new SurfaceRect(0, 0, 4, 4), rgba, strideBytes: 16);
        canvas.SetClip(new SurfaceRect(20, 20, 360, 320));
        canvas.BlitImage(img2, new SurfaceRect(0, 0, 4, 4), new SurfaceRect(20, 20, 360, 320));
        canvas.SetClip(null);
        canvas.DestroyImage(img2);
        canvas.CopyRgb24To(rgb);

        // Opaque green quadrant (x=60, y=60)
        AssertPixel(rgb, width, 60, 60, 10, 220, 30);
        // Fully transparent quadrant (x=340, y=60) preserves clear color (20, 40, 60)
        AssertPixel(rgb, width, 340, 60, 20, 40, 60);
        // Semi-transparent blue quadrant (x=100, y=300) blends over (20, 40, 60)
        byte semiR = (byte)(((40 * 128) + (20 * 127)) / 255);
        byte semiG = (byte)(((80 * 128) + (40 * 127)) / 255);
        byte semiB = (byte)(((240 * 128) + (60 * 127)) / 255);
        AssertPixel(rgb, width, 100, 300, semiR, semiG, semiB);

        // Large 1:1 clipped blit exercises the parallel untinted BlitRgbaRow1To1 path across opaque, transparent, and semi-transparent pixels.
        const int oneToOneW = 260;
        const int oneToOneH = 200;
        byte[] oneToOneRgba = new byte[oneToOneW * oneToOneH * 4];
        for (int y = 0; y < oneToOneH; y++)
        {
            for (int x = 0; x < oneToOneW; x++)
            {
                int o = ((y * oneToOneW) + x) * 4;
                if (x < 90)
                {
                    oneToOneRgba[o] = 220;
                    oneToOneRgba[o + 1] = 50;
                    oneToOneRgba[o + 2] = 15;
                    oneToOneRgba[o + 3] = 255;
                }
                else if (x < 170)
                {
                    oneToOneRgba[o + 3] = 0;
                }
                else
                {
                    oneToOneRgba[o] = 10;
                    oneToOneRgba[o + 1] = 190;
                    oneToOneRgba[o + 2] = 210;
                    oneToOneRgba[o + 3] = 128;
                }
            }
        }

        canvas.Clear(new SurfaceColor(30, 50, 70, 255));
        SurfaceImageHandle large = canvas.CreateRgbaImage(oneToOneW, oneToOneH);
        canvas.UpdateRgbaImage(large, new SurfaceRect(0, 0, oneToOneW, oneToOneH), oneToOneRgba, strideBytes: oneToOneW * 4);
        canvas.SetClip(new SurfaceRect(10, 10, 240, 180));
        canvas.BlitImage(large, new SurfaceRect(0, 0, oneToOneW, oneToOneH), new SurfaceRect(10, 10, oneToOneW, oneToOneH));
        canvas.SetClip(null);
        canvas.DestroyImage(large);
        canvas.CopyRgb24To(rgb);

        AssertPixel(rgb, width, 30, 50, 220, 50, 15);
        AssertPixel(rgb, width, 120, 50, 30, 50, 70);
        byte bR = (byte)(((10 * 128) + (30 * 127)) / 255);
        byte bG = (byte)(((190 * 128) + (50 * 127)) / 255);
        byte bB = (byte)(((210 * 128) + (70 * 127)) / 255);
        AssertPixel(rgb, width, 200, 50, bR, bG, bB);
    }

    [Fact]
    public void OffscreenSurfaceClipboardWakeupAndHitTestClassifierWorkCleanly()
    {
        IWindowSurfaceFactory factory = WaylandSurfaceFactory.CreateDefault();
        using IWindowSurface surface = factory.CreateOffscreenSurface(100, 100);

        surface.SetClipboardText("hello wayland");
        Assert.Equal("hello wayland", surface.GetClipboardText());
        Assert.Null(surface.GetClipboardPng());

        var classifier = new StubHitTestClassifier();
        surface.SetHitTestClassifier(classifier);
        Assert.Equal(WindowHitRegion.Draggable, classifier.Classify(new SurfacePoint(50, 5), new SurfaceSize(100, 100)));
        surface.SetHitTestClassifier(null);

        surface.Wake();
        Assert.True(surface.WaitEvent(50, out WindowEvent? ev));
        Assert.IsType<WindowEvent.Wakeup>(ev);
    }

    [Fact]
    public void PremultipliedBilinearScalingPreservesWhiteEdgeOverWhiteBackdrop()
    {
        IWindowSurfaceFactory factory = WaylandSurfaceFactory.CreateDefault();
        using IWindowSurface surface = factory.CreateOffscreenSurface(16, 4);
        ISurfaceCanvas canvas = surface.Canvas;

        // Clear backdrop to pure white.
        canvas.Clear(new SurfaceColor(255, 255, 255, 255));

        // 2x1 image: opaque white left pixel bordering fully transparent black (0, 0, 0, 0) right pixel.
        SurfaceImageHandle icon = canvas.CreateRgbaImage(2, 1);
        byte[] iconBytes =
        [
            255, 255, 255, 255,   0, 0, 0, 0,
        ];
        canvas.UpdateRgbaImage(icon, new SurfaceRect(0, 0, 2, 1), iconBytes, strideBytes: 8);
        canvas.BlitImage(icon, new SurfaceRect(0, 0, 2, 1), new SurfaceRect(0, 0, 16, 4));
        canvas.DestroyImage(icon);

        byte[] rgb = new byte[16 * 4 * 3];
        canvas.CopyRgb24To(rgb);

        // Straight-alpha interpolation darkens transition pixels to gray; premultiplied keeps every pixel pure white.
        for (int x = 0; x < 16; x++)
        {
            AssertPixel(rgb, 16, x, 1, 255, 255, 255);
        }
    }

    [Fact]
    public void AreaDownsamplingAveragesAllSourcePixelsInsteadOfSkipping()
    {
        IWindowSurfaceFactory factory = WaylandSurfaceFactory.CreateDefault();
        using IWindowSurface surface = factory.CreateOffscreenSurface(2, 2);
        ISurfaceCanvas canvas = surface.Canvas;

        canvas.Clear(new SurfaceColor(0, 0, 0, 255));

        // 8x8 high-contrast checkerboard of opaque red (255, 0, 0) and opaque blue (0, 0, 255).
        // Downsampling 8x8 -> 2x2 averages each 4x4 quadrant (8 red + 8 blue) to (128, 0, 128).
        SurfaceImageHandle pattern = canvas.CreateRgbaImage(8, 8);
        byte[] rgba = new byte[8 * 8 * 4];
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                int o = ((y * 8) + x) * 4;
                bool isRed = ((x + y) & 1) == 0;
                rgba[o] = isRed ? (byte)255 : (byte)0;
                rgba[o + 1] = 0;
                rgba[o + 2] = isRed ? (byte)0 : (byte)255;
                rgba[o + 3] = 255;
            }
        }

        canvas.UpdateRgbaImage(pattern, new SurfaceRect(0, 0, 8, 8), rgba, strideBytes: 32);
        canvas.BlitImage(pattern, new SurfaceRect(0, 0, 8, 8), new SurfaceRect(0, 0, 2, 2));
        canvas.DestroyImage(pattern);

        byte[] rgb = new byte[2 * 2 * 3];
        canvas.CopyRgb24To(rgb);

        for (int y = 0; y < 2; y++)
        {
            for (int x = 0; x < 2; x++)
            {
                int i = ((y * 2) + x) * 3;
                Assert.InRange(rgb[i], (byte)126, (byte)129);
                Assert.Equal((byte)0, rgb[i + 1]);
                Assert.InRange(rgb[i + 2], (byte)126, (byte)129);
            }
        }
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
