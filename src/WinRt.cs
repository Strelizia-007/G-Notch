using System;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Storage.Streams;

// Bridges WinRT async ops to Tasks. Needed because the compiler that ships with Windows can't find the
// framework's GetAwaiter for the split System32\WinMetadata files (no Windows SDK on this PC).
static class WinRt
{
    public static Task<T> Run<T>(IAsyncOperation<T> op)
    {
        var tcs = new TaskCompletionSource<T>();
        op.Completed = (o, s) =>
        {
            if (s == AsyncStatus.Completed) tcs.TrySetResult(o.GetResults());
            else tcs.TrySetException(o.ErrorCode ?? new OperationCanceledException());
        };
        return tcs.Task;
    }

    public static Task Run(IAsyncAction op)
    {
        var tcs = new TaskCompletionSource<bool>();
        op.Completed = (o, s) =>
        {
            if (s == AsyncStatus.Completed) tcs.TrySetResult(true);
            else tcs.TrySetException(o.ErrorCode ?? new OperationCanceledException());
        };
        return tcs.Task;
    }

    public static async Task<byte[]> ReadAll(IRandomAccessStreamReference reference)
    {
        if (reference == null) return null;
        using (var stream = await Run(reference.OpenReadAsync()))
        {
            var reader = new DataReader(stream);
            uint size = (uint)stream.Size;
            await Run(reader.LoadAsync(size));
            var bytes = new byte[size];
            reader.ReadBytes(bytes);
            return bytes;
        }
    }
}
