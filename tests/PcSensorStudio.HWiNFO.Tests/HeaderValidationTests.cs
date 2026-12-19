using PcSensorStudio.HWiNFO.Interop;
using PcSensorStudio.HWiNFO.Tests.Support;

namespace PcSensorStudio.HWiNFO.Tests;

public class HeaderValidationTests
{
    [Fact]
    public void Wrong_signature_is_reported_as_inactive()
    {
        var data = Fixture.LoadCapture();
        Fixture.WriteUInt32(data, HwinfoLayout.Header.Signature, 0x44414544); // « DEAD »

        Assert.Equal(HeaderValidation.Inactive, HwinfoHeader.Read(data).Validate(data.Length));
    }

    [Fact]
    public void Element_smaller_than_known_layout_is_unsupported()
    {
        var data = Fixture.LoadCapture();
        Fixture.WriteUInt32(data, HwinfoLayout.Header.ReadingSize, 200);

        Assert.Equal(HeaderValidation.Unsupported, HwinfoHeader.Read(data).Validate(data.Length));
    }

    [Fact]
    public void Absurd_element_count_is_unsupported()
    {
        var data = Fixture.LoadCapture();
        Fixture.WriteUInt32(data, HwinfoLayout.Header.ReadingCount, uint.MaxValue);

        Assert.Equal(HeaderValidation.Unsupported, HwinfoHeader.Read(data).Validate(data.Length));
    }

    [Fact]
    public void Sections_beyond_available_memory_are_out_of_bounds()
    {
        var data = Fixture.LoadCapture();

        Assert.Equal(HeaderValidation.OutOfBounds, HwinfoHeader.Read(data).Validate(data.Length - 1));
    }

    [Fact]
    public void Too_short_header_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => HwinfoHeader.Read(new byte[20]));
    }
}
