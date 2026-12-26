using LivingWorld.Net;
using Xunit;
namespace LivingWorld.Net.Tests;

public class Addresses
{
    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1", Protocol.Port)]
    [InlineData("  192.168.1.20:24611 ", "192.168.1.20", 24611)]
    [InlineData("play.example.org:7", "play.example.org", 7)]
    [InlineData("fe80::1", "fe80::1", Protocol.Port)]
    [InlineData("[fe80::1]:99", "fe80::1", 99)]
    public void AnAddressIsReadAsItIsWritten(string text, string host, int port) { Assert.True(Address.Read(text, out var h, out int p)); Assert.Equal((host, port), (h, p)); }

    [Theory]
    [InlineData("")] [InlineData("my friend")] [InlineData("127.0.0.1:")] [InlineData("127.0.0.1:0")] [InlineData("127.0.0.1:70000")] [InlineData("127.0.0.1:-5")] [InlineData("[fe80::1")] [InlineData(":24610")] [InlineData("http://a.b/c")]
    public void WhatCannotBeAnAddressIsRefused(string text) => Assert.False(Address.Read(text, out _, out _));

    /// <summary>Whoever gets no answer hears what to look into, which is not the same in the house and from outside it.</summary>
    [Fact]
    public void WhoeverGetsNoAnswerHearsWhatToLookInto()
    {
        string near = Address.NoAnswer("192.168.1.20", 24610), far = Address.NoAnswer("81.2.69.142", 24611), name = Address.NoAnswer("play.example.org", 24610);
        Assert.Contains("only on the same network", near); Assert.DoesNotContain("router", near); Assert.Contains("81.2.69.142:24611", far); foreach (string s in new[] { far, name }) Assert.Contains("router", s); Assert.All(new[] { near, far, name }, s => Assert.Contains("firewall", s));
        using var v = new Visit("no-such-computer.invalid"); for (int i = 0; i < 300 && v.Gone == null; i++) { v.Step(0.02); Thread.Sleep(20); } Assert.Contains("no computer called no-such-computer.invalid", v.Gone); Assert.False(v.Dropped);
    }
}
