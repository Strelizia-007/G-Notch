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
            try { if (s == AsyncStatus.Completed) tcs.TrySetResult(o.GetResults()); else tcs.TrySetException(o.ErrorCode ?? new OperationCanceledException()); }
            catch (Exception e) { tcs.TrySetException(e); }   // or whoever waits would wait for ever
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

    // Windows' own memory and files, without .NET's stream helpers (they are built against other type names)
    [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("905a0fef-bc53-11df-8c49-001e4fc686da"), System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
    interface IBytes { void Get(out System.IntPtr p); }
    public static void Fill(Windows.Storage.Streams.Buffer to, byte[] from) { System.IntPtr p; ((IBytes)(object)to).Get(out p); System.Runtime.InteropServices.Marshal.Copy(from, 0, p, from.Length); to.Length = (uint)from.Length; }
    public static void Read(Windows.Storage.Streams.Buffer from, byte[] to) { System.IntPtr p; ((IBytes)(object)from).Get(out p); System.Runtime.InteropServices.Marshal.Copy(p, to, 0, to.Length); System.GC.KeepAlive(from); }   // p dies with it
    public static async Task<IRandomAccessStream> Open(string path, bool write)
    {
        var f = await Run(Windows.Storage.StorageFile.GetFileFromPathAsync(path)); return await Run(f.OpenAsync(write ? Windows.Storage.FileAccessMode.ReadWrite : Windows.Storage.FileAccessMode.Read));
    }

    public static async Task<byte[]> ReadAll(IRandomAccessStreamReference reference)
    {
        if (reference == null) return null;
        using (var stream = await Run(reference.OpenReadAsync()))
        using (var reader = new DataReader(stream))   // closed here, or the clean-up thread closes the stream once more, whenever it likes
        {
            uint size = await Run(reader.LoadAsync((uint)stream.Size));
            var bytes = new byte[size];
            reader.ReadBytes(bytes);
            return bytes;
        }
    }
}
