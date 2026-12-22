using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Brollo.Api.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace Brollo.Api.Tests;

public sealed class ModelDownloaderTests : IDisposable
{
    private static readonly byte[] Content = [.. Enumerable.Range(0, 1000).Select(number => (byte)number)];

    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly FileServer _server = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private string FilePath => Path.Combine(_root, "models", "model.onnx");

    private string UnfinishedPath => $"{FilePath}.part";

    public void Dispose()
    {
        _server.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task A_broken_download_continues_where_it_stopped()
    {
        _server.MaxBytes = 400;
        var progress = new List<long>();

        await Download(progress.Add);

        Assert.Equal(Content, await File.ReadAllBytesAsync(FilePath, Cancellation));
        Assert.Equal([null, 400, 800], _server.Starts);
        Assert.Equal(1000, progress[^1]);
        Assert.False(File.Exists(UnfinishedPath));
    }

    [Fact]
    public async Task A_server_that_can_not_continue_sends_everything_again()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllBytesAsync(UnfinishedPath, new byte[300], Cancellation);
        _server.SupportsRanges = false;

        await Download();

        Assert.Equal(Content, await File.ReadAllBytesAsync(FilePath, Cancellation));
    }

    [Fact]
    public async Task A_damaged_file_is_not_used()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllBytesAsync(UnfinishedPath, new byte[300], Cancellation);

        await Assert.ThrowsAsync<DownloadException>(() => Download());

        Assert.Empty(Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Without_a_connection_the_first_part_is_kept()
    {
        _server.MaxBytes = 150;

        var exception = await Assert.ThrowsAsync<DownloadException>(() => Download());

        Assert.Contains("internet connection", exception.Message);
        Assert.Equal(750, new FileInfo(UnfinishedPath).Length);
    }

    [Fact]
    public async Task A_connection_that_fails_while_reading_is_tried_again()
    {
        _server.MaxBytes = 400;
        _server.BreaksConnection = true;

        await Download();

        Assert.Equal(Content, await File.ReadAllBytesAsync(FilePath, Cancellation));
        Assert.Equal([null, 400, 800], _server.Starts);
    }

    [Fact]
    public async Task A_missing_file_is_not_tried_again()
    {
        _server.IsMissing = true;

        var exception = await Assert.ThrowsAsync<DownloadException>(() => Download());

        Assert.Contains("not available", exception.Message);
        Assert.Single(_server.Starts);
    }

    private async Task Download(Action<long>? onProgress = null)
    {
        using var client = new HttpClient(_server, disposeHandler: false);
        var downloader = new ModelDownloader(client, NullLogger<ModelDownloader>.Instance) { RetryDelay = TimeSpan.Zero };
        var file = new ModelFile(
            "model.onnx", Content.Length, Convert.ToHexStringLower(SHA256.HashData(Content)), "model.onnx");
        await downloader.Download(
            file, new Uri("https://example.com/model.onnx"), UnfinishedPath, FilePath, onProgress ?? (_ => { }),
            Cancellation);
    }

    private sealed class FileServer : HttpMessageHandler
    {
        public int MaxBytes { get; set; } = int.MaxValue;

        public bool SupportsRanges { get; set; } = true;

        public bool BreaksConnection { get; set; }

        public bool IsMissing { get; set; }

        public List<long?> Starts { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var start = request.Headers.Range?.Ranges.Single().From;
            Starts.Add(start);
            if (IsMissing)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            var isPart = SupportsRanges && start is not null;
            var content = Content.Skip(isPart ? (int)start! : 0).Take(MaxBytes).ToArray();
            var response = new HttpResponseMessage(isPart ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
            {
                Content = new StreamContent(BreaksConnection ? new BrokenStream(content) : new MemoryStream(content)),
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return Task.FromResult(response);
        }
    }

    private sealed class BrokenStream(byte[] content) : MemoryStream(content)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var count = await base.ReadAsync(buffer, cancellationToken);
            return count > 0 ? count : throw new IOException("The connection was reset.");
        }
    }
}
