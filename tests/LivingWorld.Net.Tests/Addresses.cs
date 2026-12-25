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
}
