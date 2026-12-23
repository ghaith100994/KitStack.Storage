using KitStack.Storage.Abstractions.Instances;
using KitStack.Storage.Abstractions.Interfaces;
using KitStack.Storage.Abstractions.Models;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace KitStack.Storage.Tests.Instances;

public class LeasedFileStorageManagerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Replaced_build_is_disposed_when_closing_its_read_stream_fails(bool disposeAsync)
    {
        var inner = Substitute.For<IFileStorageManager, IDisposable>();
        inner.OpenReadAsync(Arg.Any<IFileEntry>(), Arg.Any<CancellationToken>()).Returns(new FailingStream());
        var leased = new LeasedFileStorageManager(
            "docs", inner, _ => throw new InvalidOperationException("no newer build"), NullLogger.Instance);

        var stream = await leased.OpenReadAsync(new FileEntry { FileLocation = "a" });
        leased.Retire();
        ((IDisposable)inner).DidNotReceive().Dispose();

        if (disposeAsync)
            await Assert.ThrowsAsync<IOException>(async () => await stream.DisposeAsync());
        else
            Assert.Throws<IOException>(stream.Dispose);

        ((IDisposable)inner).Received(1).Dispose();
    }

    private sealed class FailingStream : MemoryStream
    {
        protected override void Dispose(bool disposing) => throw new IOException("connection lost");

        public override ValueTask DisposeAsync() => throw new IOException("connection lost");
    }
}
