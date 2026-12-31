using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class MonitorDipTests
{
    [Fact]
    public void PixelsToDip_100_percent_is_identity()
    {
        Assert.Equal(1920, MonitorDip.PixelsToDip(1920, 1.0));
        Assert.Equal(1080, MonitorDip.PixelsToDip(1080, 1.0));
        Assert.Equal(0, MonitorDip.PixelsToDip(0, 1.0));
    }

    [Fact]
    public void PixelsToDip_150_percent_divides_by_1_5()
    {
        Assert.Equal(1280, MonitorDip.PixelsToDip(1920, 1.5));
        Assert.Equal(720, MonitorDip.PixelsToDip(1080, 1.5));
    }

    [Fact]
    public void WorkArea_100_percent_keeps_pixel_bounds_as_dips()
    {
        var dip = MonitorDip.WorkAreaToDip(0, 0, 1920, 1040, 1.0, 1.0);
        Assert.Equal(0, dip.Left);
        Assert.Equal(0, dip.Top);
        Assert.Equal(1920, dip.Width);
        Assert.Equal(1040, dip.Height);
    }

    [Fact]
    public void WorkArea_150_percent_converts_size_to_dips()
    {
        var dip = MonitorDip.WorkAreaToDip(0, 0, 1920, 1040, 1.5, 1.5);
        Assert.Equal(0, dip.Left);
        Assert.Equal(0, dip.Top);
        Assert.Equal(1280, dip.Width);
        Assert.Equal(1040 / 1.5, dip.Height, 5);
    }

    [Fact]
    public void WorkArea_nonzero_origin_converts_left_and_top()
    {
        var dip = MonitorDip.WorkAreaToDip(1920, 40, 1920, 1040, 1.5, 1.5);
        Assert.Equal(1280, dip.Left);
        Assert.Equal(40 / 1.5, dip.Top, 5);
        Assert.Equal(1280, dip.Width);
        Assert.Equal(1040 / 1.5, dip.Height, 5);
    }

    [Fact]
    public void WorkArea_negative_origin_preserves_sign()
    {
        var dip = MonitorDip.WorkAreaToDip(-1920, -200, 1920, 1080, 1.5, 1.5);
        Assert.Equal(-1280, dip.Left);
        Assert.Equal(-200 / 1.5, dip.Top, 5);
        Assert.Equal(1280, dip.Width);
        Assert.Equal(720, dip.Height);
    }

    [Fact]
    public void WorkArea_negative_origin_at_100_percent_is_identity()
    {
        var dip = MonitorDip.WorkAreaToDip(-2560, 0, 2560, 1400, 1.0, 1.0);
        Assert.Equal(-2560, dip.Left);
        Assert.Equal(0, dip.Top);
        Assert.Equal(2560, dip.Width);
        Assert.Equal(1400, dip.Height);
    }

    [Fact]
    public void ResponsiveRowHeight_uses_work_area_dips_not_raw_pixels()
    {
        // 1080 px at 150% is 720 DIP. Reserve 100 → 620 / 6 ≈ 103.33, not 160.
        var dipRows = MonitorDip.ResponsiveRowHeight(1080, 1.5);
        Assert.Equal(Math.Clamp((720 - 100) / 6.0, 40, 160), dipRows, 5);
        Assert.True(dipRows < 160);

        var pixelAsDip = Math.Clamp((1080 - 100) / 6.0, 40, 160);
        Assert.Equal(160, pixelAsDip);
        Assert.NotEqual(pixelAsDip, dipRows);

        Assert.Equal(Math.Clamp((1040 - 100) / 6.0, 40, 160), MonitorDip.ResponsiveRowHeight(1040, 1.0), 5);
    }

    [Fact]
    public void Invalid_scale_falls_back_to_100_percent()
    {
        Assert.Equal(1920, MonitorDip.PixelsToDip(1920, 0));
        Assert.Equal(1920, MonitorDip.PixelsToDip(1920, -1));
        Assert.Equal(1.0, MonitorDip.NormalizeScale(double.NaN));
    }
}
