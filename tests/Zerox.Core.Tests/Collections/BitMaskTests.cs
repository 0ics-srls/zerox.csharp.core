using System.Buffers.Binary;
using Zerox.Core.Collections;

namespace Zerox.Core.Tests.Collections;

public sealed class BitMaskTests
{
    private readonly BitMask _a = Mask(100, 10, 20, 30, 40, 50);
    private readonly BitMask _b = Mask(100, 10, 30, 50, 70, 90);

    [Fact]
    public void Test_Count()
    {
        Assert.Equal(5, _a.Count);
        Assert.Equal(5, _b.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => _a.Set(101));
        Assert.Throws<ArgumentOutOfRangeException>(() => _a.Set(-1));
    }

    [Fact]
    public void Test_Get()
    {
        Assert.True(_a.Get(10) && _a.Get(20) && _a.Get(30) && _a.Get(40) && _a.Get(50));
        Assert.False(_a.Get(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => _a.Get(101));
        Assert.Throws<ArgumentOutOfRangeException>(() => _a.Get(-1));
    }

    [Fact]
    public void Test_Reset()
    {
        foreach (var bit in new[] { 10, 20, 30, 40, 50 })
            _a.Reset(bit);

        Assert.Equal(0, _a.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => _a.Reset(101));
        Assert.Throws<ArgumentOutOfRangeException>(() => _a.Reset(-1));
    }

    [Fact]
    public void Test_Logic()
    {
        Assert.Equal(7, (_a | _b).Count);
        Assert.Equal(3, (_a & _b).Count);
        var same = _a;
        Assert.True(_a == same);
        Assert.True(_a != _b);
    }

    [Fact]
    public void Test_IndexList()
        => Assert.Equal([10, 20, 30, 40, 50], _a.GetSetBits());

    [Fact]
    public void Should_LeaveTheOperandsUnchanged_WhenCompared()
    {
        _ = _a == _b;
        _ = _a | _b;
        _ = _a & _b;

        _a.GetSetBits().Should().Equal(10, 20, 30, 40, 50);
        _b.GetSetBits().Should().Equal(10, 30, 50, 70, 90);
    }

    [Fact]
    public void Should_BeEqual_WhenTwoMasksHoldTheSameBits()
    {
        var copy = Mask(100, 10, 20, 30, 40, 50);

        (_a == copy).Should().BeTrue();
        _a.Equals(copy).Should().BeTrue();
        _a.GetHashCode().Should().Be(copy.GetHashCode());
        (Mask(101, 10, 20, 30, 40, 50) == _a).Should().BeFalse();
    }

    [Fact]
    public void Should_CountAcrossWords_WhenTheMaskIsLongerThan64Bits()
    {
        var mask = Mask(200, 0, 63, 64, 199);

        mask.Count.Should().Be(4);
        mask.GetSetBits().Should().Equal(0, 63, 64, 199);
    }

    [Fact]
    public void Should_Throw_WhenCombiningMasksOfDifferentSizes()
    {
        FluentActions.Invoking(() => _a | new BitMask(64)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => _a & new BitMask(64)).Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(1000)]
    public void Serialize_ThenDeserialize_IsTheSameMask(int size)
    {
        var mask = WithBits(size);
        using var stream = new MemoryStream();

        mask.Serialize(stream);
        stream.Position = 0;
        var restored = BitMask.Deserialize(stream);

        restored.Equals(mask).Should().BeTrue();
        restored.Size.Should().Be(size);
        restored.GetSetBits().Should().Equal(mask.GetSetBits());
    }

    [Fact]
    public void Serialize_WritesItsSizeThenItsWordsLittleEndian()
    {
        var mask = Mask(65, 10, 64);
        using var stream = new MemoryStream();

        mask.Serialize(stream);

        stream.ToArray().Should().Equal(Bytes(65, 1UL << 10, 1UL));
    }

    [Fact]
    public void Serialize_AfterOtherBytes_WritesWhereTheStreamStands()
    {
        var mask = Mask(100, 10);
        using var stream = new MemoryStream();
        stream.WriteByte(0xAB);

        mask.Serialize(stream);

        stream.ToArray().Should().Equal([0xAB, .. Bytes(100, 1UL << 10, 0)]);
    }

    [Fact]
    public void Deserialize_BetweenOtherBytes_ReadsItsOwnBytesAndLeavesTheStreamAfterThem()
    {
        using var stream = new MemoryStream([0xAB, .. Bytes(100, 1UL << 10, 0), 0xCD]);
        stream.Position = 1;

        var restored = BitMask.Deserialize(stream);

        restored.GetSetBits().Should().Equal(10);
        stream.ReadByte().Should().Be(0xCD);
    }

    [Theory]
    [MemberData(nameof(CutBytes))]
    public void Deserialize_AStreamThatEndsBeforeTheMask_Throws(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);

        FluentActions.Invoking(() => BitMask.Deserialize(stream)).Should().Throw<EndOfStreamException>();
    }

    public static TheoryData<byte[]> CutBytes()
    {
        var data = new TheoryData<byte[]>();
        // Not even the size itself fits.
        data.Add([0x64, 0x00]);
        // The words are cut in the middle.
        data.Add(Bytes(100, 1UL << 10, 0)[..11]);
        // One word less than a size of 100 needs.
        data.Add(Bytes(100, 1UL << 10));
        return data;
    }

    [Theory]
    [MemberData(nameof(BytesNoMaskWrites))]
    public void Deserialize_BytesNoMaskWrites_Throws(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);

        FluentActions.Invoking(() => BitMask.Deserialize(stream)).Should().Throw<InvalidDataException>();
    }

    public static TheoryData<byte[]> BytesNoMaskWrites()
    {
        var data = new TheoryData<byte[]>();
        // A negative size.
        data.Add(Bytes(-1));
        // A bit set outside the size: a size of 65 holds only bit 0 of the second word.
        data.Add(Bytes(65, 1UL, 1UL << 1));
        return data;
    }

    [Fact]
    public void Resized_Larger_KeepsItsBitsAndTheNewOnesAreUnset()
    {
        var mask = Mask(100, 10, 64, 99);

        var grown = mask.Resized(200);

        grown.Size.Should().Be(200);
        grown.GetSetBits().Should().Equal(10, 64, 99);
        grown.Get(150).Should().BeFalse();
        grown.Get(199).Should().BeFalse();
    }

    [Fact]
    public void Resized_Smaller_DropsTheBitsPastTheSize()
    {
        var mask = Mask(200, 10, 64, 150, 199);

        var shrunk = mask.Resized(100);

        shrunk.Size.Should().Be(100);
        shrunk.GetSetBits().Should().Equal(10, 64);
    }

    private static BitMask Mask(int size, params int[] bits)
    {
        var mask = new BitMask(size);
        foreach (var bit in bits)
            mask.Set(bit);
        return mask;
    }

    private static BitMask WithBits(int size)
    {
        var mask = new BitMask(size);
        var bits = new[] { 0, size / 2, size - 1 }.Distinct().Where(bit => bit >= 0 && bit < size);
        foreach (var bit in bits)
            mask.Set(bit);
        return mask;
    }

    private static byte[] Bytes(int size, params ulong[] words)
    {
        var bytes = new byte[4 + 8 * words.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, size);
        for (var i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(4 + 8 * i, 8), words[i]);
        return bytes;
    }
}
