using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NppDB
{
    public static class Entry
    {
        private delegate int SetInfo(NppData data);
        private delegate IntPtr Commands(ref int count);
        private delegate void Notify(ref Sci_NotifyHeader header);
        private delegate IntPtr Message(uint msg, UIntPtr wp, IntPtr lp);
        private static readonly NppDBPlugin plugin = new NppDBPlugin();
        // The CLR must retain every delegate for the lifetime of the native plugin.
        private static readonly Delegate[] callbacks = {
            new SetInfo(Configure), new Commands(plugin.getFuncsArray),
            new Notify(OnNotify), new Message(OnMessage)
        };

        public static int Initialize(string address)
        {
            var table = new IntPtr(long.Parse(address, CultureInfo.InvariantCulture));
            for (int i = 0; i < callbacks.Length; ++i)
                Marshal.WriteIntPtr(table, i * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(callbacks[i]));
            return 0;
        }

        private static int Configure(NppData data)
        {
            try { plugin.setInfo(data); return 1; }
            catch (Exception ex) { MessageBox.Show(ex.ToString(), "NppDB"); return 0; }
        }

        private static void OnNotify(ref Sci_NotifyHeader header)
        {
            plugin.beNotified(header);
        }

        private static IntPtr OnMessage(uint msg, UIntPtr wp, IntPtr lp)
        {
            return plugin.messageProc(msg, wp, lp) ? new IntPtr(1) : IntPtr.Zero;
        }
    }
}
