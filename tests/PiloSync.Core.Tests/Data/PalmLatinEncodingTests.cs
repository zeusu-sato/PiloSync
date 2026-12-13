using PiloSync.Protocol;
using Xunit;

namespace PiloSync.Core.Tests.Data;

public class PalmLatinEncodingTests
{
    [Fact]
    public void AllBytesRoundTrip()
    {
        var encoding = new PalmLatinEncoding();
        var bytes = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        Assert.Equal(bytes, encoding.GetBytes(encoding.GetString(bytes)));
    }

    [Theory]
    [InlineData("Café", "436166E9")]
    [InlineData("Señor", "5365F16F72")]
    public void LatinNamesRoundTrip(string name, string hex)
    {
        var encoding = new PalmLatinEncoding();
        var bytes = Convert.FromHexString(hex);
        Assert.Equal(bytes, encoding.GetBytes(name));
        Assert.Equal(name, encoding.GetString(bytes));
    }
}
