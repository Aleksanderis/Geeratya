using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Geeratya.Platform.Secrets;

/// <summary>
/// The functions of libsecret and GLib that <see cref="NativeLibSecret"/> calls. Nothing is loaded before the first
/// call, so a system without them only fails there (<see cref="DllNotFoundException"/>).
/// </summary>
internal static partial class LibSecretImports
{
    internal const string Glib = "libglib-2.0.so.0";

    private const string Secret = "libsecret-1.so.0";
    private const string GObject = "libgobject-2.0.so.0";
    private const string Gio = "libgio-2.0.so.0";

    [LibraryImport(Secret, EntryPoint = "secret_service_get_sync")]
    internal static partial IntPtr ServiceGet(int flags, IntPtr cancellable, out IntPtr error);

    [LibraryImport(Secret, EntryPoint = "secret_service_search_sync")]
    internal static partial IntPtr ServiceSearch(
        IntPtr service,
        IntPtr schema,
        IntPtr attributes,
        int flags,
        IntPtr cancellable,
        out IntPtr error);

    [LibraryImport(Secret, EntryPoint = "secret_service_store_sync")]
    internal static partial int ServiceStore(
        IntPtr service,
        IntPtr schema,
        IntPtr attributes,
        IntPtr collection,
        IntPtr label,
        IntPtr value,
        IntPtr cancellable,
        out IntPtr error);

    [LibraryImport(Secret, EntryPoint = "secret_item_get_locked")]
    internal static partial int ItemGetLocked(IntPtr item);

    [LibraryImport(Secret, EntryPoint = "secret_item_get_secret")]
    internal static partial IntPtr ItemGetSecret(IntPtr item);

    [LibraryImport(Secret, EntryPoint = "secret_item_delete_sync")]
    internal static partial int ItemDelete(IntPtr item, IntPtr cancellable, out IntPtr error);

    [LibraryImport(Secret, EntryPoint = "secret_value_new")]
    internal static partial IntPtr ValueNew(IntPtr secret, nint length, IntPtr contentType);

    [LibraryImport(Secret, EntryPoint = "secret_value_get")]
    internal static partial IntPtr ValueGet(IntPtr value, out nuint length);

    [LibraryImport(Secret, EntryPoint = "secret_value_unref")]
    internal static partial void ValueUnref(IntPtr value);

    [LibraryImport(Glib, EntryPoint = "g_hash_table_new")]
    internal static partial IntPtr HashTableNew(IntPtr hashFunction, IntPtr equalFunction);

    [LibraryImport(Glib, EntryPoint = "g_hash_table_insert")]
    internal static partial int HashTableInsert(IntPtr table, IntPtr key, IntPtr value);

    [LibraryImport(Glib, EntryPoint = "g_hash_table_unref")]
    internal static partial void HashTableUnref(IntPtr table);

    [LibraryImport(Glib, EntryPoint = "g_list_free")]
    internal static partial void ListFree(IntPtr list);

    [LibraryImport(Glib, EntryPoint = "g_error_free")]
    internal static partial void ErrorFree(IntPtr error);

    [LibraryImport(Glib, EntryPoint = "g_quark_to_string")]
    internal static partial IntPtr QuarkToString(uint quark);

    [LibraryImport(Glib, EntryPoint = "g_log_set_default_handler")]
    internal static unsafe partial IntPtr LogSetDefaultHandler(
        delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, IntPtr, void> handler,
        IntPtr data);

    [LibraryImport(GObject, EntryPoint = "g_object_unref")]
    internal static partial void ObjectUnref(IntPtr instance);

    [LibraryImport(Gio, EntryPoint = "g_cancellable_new")]
    internal static partial IntPtr CancellableNew();

    [LibraryImport(Gio, EntryPoint = "g_cancellable_cancel")]
    internal static partial void CancellableCancel(IntPtr cancellable);

    [LibraryImport(Gio, EntryPoint = "g_bus_get_sync")]
    internal static partial IntPtr BusGet(int busType, IntPtr cancellable, out IntPtr error);

    [LibraryImport(Gio, EntryPoint = "g_dbus_connection_set_exit_on_close")]
    internal static partial void ConnectionSetExitOnClose(IntPtr connection, int exitOnClose);

    [LibraryImport(Gio, EntryPoint = "g_dbus_connection_is_closed")]
    internal static partial int ConnectionIsClosed(IntPtr connection);

    /// <summary>Drops a GLib log message: its default handler would write it over the terminal screen.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    [SuppressMessage("Style", "IDE0060", Justification = "The signature of a GLib log handler.")]
    internal static void IgnoreLog(IntPtr domain, int level, IntPtr message, IntPtr data)
    {
    }
}
