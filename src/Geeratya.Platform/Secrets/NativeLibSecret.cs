using System.Runtime.InteropServices;
using System.Text;

namespace Geeratya.Platform.Secrets;

/// <summary>
/// <see cref="ILibSecret"/> over the system's libsecret. Items carry no schema and the attributes <c>service</c> and
/// <c>account</c>, as <c>secret-tool</c> stored them, so tokens saved by earlier versions are still found.
/// </summary>
public sealed class NativeLibSecret : ILibSecret
{
    private const string ServiceAttribute = "service";
    private const string ServiceName = "geeratya";
    private const string AccountAttribute = "account";
    private const string Label = "Geeratya Jira API token";
    private const string ContentType = "text/plain";

    // Values of the C enums (SecretServiceFlags, SecretSearchFlags, GBusType, GIOErrorEnum, GDBusError, SecretError).
    private const int OpenSession = 2;
    private const int SearchAll = 2;
    private const int SearchUnlock = 4;
    private const int SearchLoadSecrets = 8;
    private const int SessionBus = 2;
    private const int IoCancelled = 19;
    private const int DbusServiceUnknown = 2;
    private const int DbusNameHasNoOwner = 3;
    private const int SecretIsLocked = 2;

    private const string IoErrors = "g-io-error-quark";
    private const string DbusErrors = "g-dbus-error-quark";
    private const string SecretErrors = "secret-error";
    private const int DetailLength = 160;

    private readonly Lock _busLock = new();
    private IntPtr _bus;

    public LibSecretReply Lookup(string account, CancellationToken cancellationToken)
    {
        return Run(account, Find, cancellationToken);
    }

    public LibSecretReply Store(string account, string secret, CancellationToken cancellationToken)
    {
        return Run(account, call => Save(call, secret), cancellationToken);
    }

    public LibSecretReply Delete(string account, CancellationToken cancellationToken)
    {
        return Run(account, Remove, cancellationToken);
    }

    // Loads the libraries, connects to the secret service, builds the attributes and hands both to the operation.
    private LibSecretReply Run(
        string account,
        Func<Call, LibSecretReply> operation,
        CancellationToken cancellationToken)
    {
        try
        {
            QuietLog();

            var cancellable = LibSecretImports.CancellableNew();

            try
            {
                using var registration = cancellationToken.Register(Cancel, cancellable);

                return Connect(account, operation, cancellable);
            }
            finally
            {
                LibSecretImports.ObjectUnref(cancellable);
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return new LibSecretReply(LibSecretStatus.MissingLibrary);
        }
    }

    private static void Cancel(object? cancellable)
    {
        LibSecretImports.CancellableCancel((IntPtr)cancellable!);
    }

    private static unsafe void QuietLog()
    {
        LibSecretImports.LogSetDefaultHandler(&LibSecretImports.IgnoreLog, IntPtr.Zero);
    }

    // Holds the session bus connection that libsecret shares for as long as the process runs: released, GLib would
    // drop it and hand libsecret a new one that ends the whole process (SIGTERM) when the bus closes.
    private bool HoldBus(IntPtr cancellable, out IntPtr error)
    {
        lock (_busLock)
        {
            error = IntPtr.Zero;

            if (_bus != IntPtr.Zero && LibSecretImports.ConnectionIsClosed(_bus) == 0)
            {
                return true;
            }

            if (_bus != IntPtr.Zero)
            {
                LibSecretImports.ObjectUnref(_bus);
            }

            _bus = LibSecretImports.BusGet(SessionBus, cancellable, out error);

            if (_bus == IntPtr.Zero)
            {
                return false;
            }

            LibSecretImports.ConnectionSetExitOnClose(_bus, 0);

            return true;
        }
    }

    private LibSecretReply Connect(string account, Func<Call, LibSecretReply> operation, IntPtr cancellable)
    {
        if (!HoldBus(cancellable, out var error))
        {
            return NoService(error);
        }

        var service = LibSecretImports.ServiceGet(OpenSession, cancellable, out error);

        if (service == IntPtr.Zero || error != IntPtr.Zero)
        {
            return NoService(error);
        }

        var glib = NativeLibrary.Load(LibSecretImports.Glib);
        var attributes = LibSecretImports.HashTableNew(
            NativeLibrary.GetExport(glib, "g_str_hash"),
            NativeLibrary.GetExport(glib, "g_str_equal"));

        // The table keeps pointers only: the strings live until it is gone.
        IntPtr[] strings =
        [
            Utf8(ServiceAttribute), Utf8(ServiceName), Utf8(AccountAttribute), Utf8(account),
        ];

        try
        {
            _ = LibSecretImports.HashTableInsert(attributes, strings[0], strings[1]);
            _ = LibSecretImports.HashTableInsert(attributes, strings[2], strings[3]);

            return operation(new Call(service, attributes, cancellable));
        }
        finally
        {
            LibSecretImports.HashTableUnref(attributes);

            foreach (var text in strings)
            {
                Marshal.FreeCoTaskMem(text);
            }

            LibSecretImports.ObjectUnref(service);
        }
    }

    private static LibSecretReply Find(Call call)
    {
        var items = Search(call, SearchAll | SearchUnlock | SearchLoadSecrets, out var failure);

        if (failure is not null)
        {
            return failure;
        }

        var locked = false;

        try
        {
            foreach (var item in items)
            {
                var value = LibSecretImports.ItemGetSecret(item);

                if (value == IntPtr.Zero)
                {
                    locked |= LibSecretImports.ItemGetLocked(item) != 0;

                    continue;
                }

                var secret = Read(value);

                LibSecretImports.ValueUnref(value);

                if (secret.Length > 0)
                {
                    return new LibSecretReply(LibSecretStatus.Ok, secret);
                }
            }
        }
        finally
        {
            Release(items);
        }

        return new LibSecretReply(locked ? LibSecretStatus.Locked : LibSecretStatus.NotFound);
    }

    private static LibSecretReply Save(Call call, string secret)
    {
        var bytes = Encoding.UTF8.GetByteCount(secret);
        var text = Utf8(secret);
        var type = Utf8(ContentType);
        var label = Utf8(Label);

        try
        {
            var value = LibSecretImports.ValueNew(text, bytes, type);
            var stored = LibSecretImports.ServiceStore(
                call.Service,
                IntPtr.Zero,
                call.Attributes,
                IntPtr.Zero,
                label,
                value,
                call.Cancellable,
                out var error);

            LibSecretImports.ValueUnref(value);

            if (error != IntPtr.Zero)
            {
                return Failure(error);
            }

            // No error and nothing stored: the unlock prompt was dismissed.
            return new LibSecretReply(stored != 0 ? LibSecretStatus.Ok : LibSecretStatus.Locked);
        }
        finally
        {
            for (var index = 0; index < bytes; index++)
            {
                Marshal.WriteByte(text, index, 0);
            }

            Marshal.FreeCoTaskMem(text);
            Marshal.FreeCoTaskMem(type);
            Marshal.FreeCoTaskMem(label);
        }
    }

    private static LibSecretReply Remove(Call call)
    {
        var items = Search(call, SearchAll | SearchUnlock, out var failure);

        if (failure is not null)
        {
            return failure;
        }

        try
        {
            foreach (var item in items)
            {
                if (LibSecretImports.ItemGetLocked(item) != 0)
                {
                    return new LibSecretReply(LibSecretStatus.Locked);
                }

                LibSecretImports.ItemDelete(item, call.Cancellable, out var error);

                if (error != IntPtr.Zero)
                {
                    return Failure(error);
                }
            }
        }
        finally
        {
            Release(items);
        }

        return new LibSecretReply(LibSecretStatus.Ok);
    }

    // The matching items (a GList, copied out and freed); the caller releases each item.
    private static List<IntPtr> Search(Call call, int flags, out LibSecretReply? failure)
    {
        var list = LibSecretImports.ServiceSearch(
            call.Service,
            IntPtr.Zero,
            call.Attributes,
            flags,
            call.Cancellable,
            out var error);
        var items = new List<IntPtr>();

        // A GList node is three pointers: data, next, previous.
        for (var node = list; node != IntPtr.Zero; node = Marshal.ReadIntPtr(node, IntPtr.Size))
        {
            items.Add(Marshal.ReadIntPtr(node));
        }

        LibSecretImports.ListFree(list);
        failure = error == IntPtr.Zero ? null : Failure(error);

        if (failure is not null)
        {
            Release(items);
        }

        return items;
    }

    private static void Release(List<IntPtr> items)
    {
        foreach (var item in items)
        {
            LibSecretImports.ObjectUnref(item);
        }
    }

    private static string Read(IntPtr value)
    {
        var pointer = LibSecretImports.ValueGet(value, out var length);
        var bytes = new byte[(int)length];

        Marshal.Copy(pointer, bytes, 0, bytes.Length);

        var secret = Encoding.UTF8.GetString(bytes);

        Array.Clear(bytes);

        return secret;
    }

    private static IntPtr Utf8(string text)
    {
        return Marshal.StringToCoTaskMemUTF8(text);
    }

    // No bus or no provider, unless the caller gave up.
    private static LibSecretReply NoService(IntPtr error)
    {
        var reply = error == IntPtr.Zero ? new LibSecretReply(LibSecretStatus.NoService) : Failure(error);

        return reply.Status == LibSecretStatus.Cancelled ? reply : new LibSecretReply(LibSecretStatus.NoService);
    }

    // Reads and frees a GError: struct { guint32 domain; gint code; gchar *message; }.
    private static LibSecretReply Failure(IntPtr error)
    {
        var quark = (uint)Marshal.ReadInt32(error);
        var code = Marshal.ReadInt32(error, sizeof(int));
        var message = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(error, 2 * sizeof(int))) ?? string.Empty;
        var domain = Marshal.PtrToStringUTF8(LibSecretImports.QuarkToString(quark)) ?? string.Empty;

        LibSecretImports.ErrorFree(error);

        var status = (domain, code) switch
        {
            (IoErrors, IoCancelled) => LibSecretStatus.Cancelled,
            (DbusErrors, DbusServiceUnknown or DbusNameHasNoOwner) => LibSecretStatus.NoService,
            (SecretErrors, SecretIsLocked) => LibSecretStatus.Locked,
            _ => LibSecretStatus.Failed,
        };
        var shown = string.Concat(message.Where(character => !char.IsControl(character)).Take(DetailLength));

        return new LibSecretReply(status, Detail: shown);
    }

    // What every operation works with.
    private sealed record Call(IntPtr Service, IntPtr Attributes, IntPtr Cancellable);
}
