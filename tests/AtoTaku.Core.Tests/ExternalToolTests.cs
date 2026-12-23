using System.Text.Json;
using AtoTaku.Core.MediaMtx;
using AtoTaku.Core.Obs;
using AtoTaku.Core.Vlc;

namespace AtoTaku.Core.Tests;

public sealed class ObsProtocolTests
{
    [Fact]
    public void ComputeAuthentication_FollowsObsWebSocketV5()
    {
        var auth = ObsProtocol.ComputeAuthentication(
            "supersecretpassword",
            salt: "lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI=",
            challenge: "+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=");

        Assert.Equal("1Ct943GAT+6YQUUX47Ia/ncufilbe6+oD6lY+5kaCu4=", auth);
    }

    [Fact]
    public void BuildIdentify_IncludesAuthenticationOnlyWhenRequested()
    {
        using var withAuth = JsonDocument.Parse("""{"op":0,"d":{"rpcVersion":1,"authentication":{"challenge":"c","salt":"s"}}}""");
        using var withoutAuth = JsonDocument.Parse("""{"op":0,"d":{"rpcVersion":1}}""");

        using var identify = JsonDocument.Parse(ObsProtocol.BuildIdentify(withAuth.RootElement, "pw"));
        using var plain = JsonDocument.Parse(ObsProtocol.BuildIdentify(withoutAuth.RootElement, "pw"));

        Assert.Equal(1, identify.RootElement.GetProperty("op").GetInt32());
        Assert.Equal(ObsProtocol.ComputeAuthentication("pw", "s", "c"), identify.RootElement.GetProperty("d").GetProperty("authentication").GetString());
        Assert.False(plain.RootElement.GetProperty("d").TryGetProperty("authentication", out _));
    }

    [Fact]
    public void BuildRequest_WrapsRequestData()
    {
        using var request = JsonDocument.Parse(ObsProtocol.BuildRequest("SetProfileParameter", "1", new { parameterCategory = "Output" }));
        var d = request.RootElement.GetProperty("d");

        Assert.Equal(6, request.RootElement.GetProperty("op").GetInt32());
        Assert.Equal("SetProfileParameter", d.GetProperty("requestType").GetString());
        Assert.Equal("1", d.GetProperty("requestId").GetString());
        Assert.Equal("Output", d.GetProperty("requestData").GetProperty("parameterCategory").GetString());
    }

    [Fact]
    public void TryGetResponse_ReturnsDataForMatchingRequest()
    {
        using var message = JsonDocument.Parse("""
            {"op":7,"d":{"requestType":"GetStreamStatus","requestId":"2","requestStatus":{"result":true,"code":100},"responseData":{"outputActive":true}}}
            """);

        Assert.False(ObsProtocol.TryGetResponse(message.RootElement, "1", out _));
        Assert.True(ObsProtocol.TryGetResponse(message.RootElement, "2", out var data));
        Assert.True(data.GetProperty("outputActive").GetBoolean());
    }

    [Fact]
    public void TryGetResponse_ThrowsWhenRequestFailed()
    {
        using var message = JsonDocument.Parse("""
            {"op":7,"d":{"requestType":"StartStream","requestId":"1","requestStatus":{"result":false,"code":500,"comment":"Streaming is already active."}}}
            """);

        var ex = Assert.Throws<ObsRequestException>(() => ObsProtocol.TryGetResponse(message.RootElement, "1", out _));
        Assert.Equal(500, ex.Code);
        Assert.Contains("Streaming is already active.", ex.Message);
    }

    [Theory]
    [InlineData("""{"parameterValue":"true","defaultParameterValue":"false"}""", "true")]
    [InlineData("""{"parameterValue":null,"defaultParameterValue":"20"}""", "20")]
    public void ParameterValue_FallsBackToDefault(string json, string expected)
    {
        using var data = JsonDocument.Parse(json);

        Assert.Equal(expected, ObsProtocol.ParameterValue(data.RootElement));
    }
}

public sealed class MediaMtxTests
{
    [Fact]
    public void BuildConfig_ListensOnlyOnLocalhost()
    {
        var yaml = MediaMtxServer.BuildConfig(new AppSettings());

        Assert.Contains("apiAddress: 127.0.0.1:9997", yaml);
        Assert.Contains("rtmpAddress: 127.0.0.1:1935", yaml);
        Assert.Contains("rtspAddress: 127.0.0.1:8554", yaml);
        Assert.Contains("rtpAddress: 127.0.0.1:", yaml);
        Assert.Contains("rtcpAddress: 127.0.0.1:", yaml);
        Assert.Contains("hls: no", yaml);
        Assert.Contains("webrtc: no", yaml);
        Assert.Contains("srt: no", yaml);
        Assert.Contains("  live/atotaku:", yaml);
    }

    [Theory]
    [InlineData("""{"name":"live/atotaku","ready":true}""", true)]
    [InlineData("""{"name":"live/atotaku","ready":false}""", false)]
    public void ParseReady(string json, bool expected)
    {
        Assert.Equal(expected, MediaMtxServer.ParseReady(json));
    }
}

public sealed class VlcTests
{
    [Fact]
    public void BuildArguments_EnablesLocalHttpInterface()
    {
        var args = VlcPlayer.BuildArguments(new AppSettings(), "pw");

        Assert.Contains("--extraintf=http", args);
        Assert.Contains("--http-host=127.0.0.1", args);
        Assert.Contains("--http-port=8090", args);
        Assert.Contains("--http-password=pw", args);
        Assert.Contains("--rtsp-tcp", args);
        Assert.Contains("--no-qt-error-dialogs", args);
    }

    [Fact]
    public void BuildArguments_MarksWindowAndVideoWithDelaySeconds()
    {
        var args = VlcPlayer.BuildArguments(new AppSettings { DelaySeconds = 360 }, "pw");

        Assert.Contains("--sub-source=marq", args);
        Assert.Contains("--marq-marquee=遅延済み 360秒", args);
        Assert.Contains("--marq-position=6", args); // 上(4)＋右(2)
        Assert.Contains("--marq-color=0x000000", args);
        Assert.Contains("--freetype-background-color=0xFFFFFF", args);
        Assert.Contains("--input-title-format=あと卓 遅延済み（360秒）← これを共有", args);
    }

    [Theory]
    [InlineData("""{"state":"playing","time":12}""", PlayerState.Playing)]
    [InlineData("""{"state":"paused"}""", PlayerState.Paused)]
    [InlineData("""{"state":"stopped"}""", PlayerState.Stopped)]
    [InlineData("""{"state":"opening"}""", PlayerState.Stopped)]
    public void ParseState(string json, PlayerState expected)
    {
        Assert.Equal(expected, VlcPlayer.ParseState(json));
    }
}
