using System.Runtime.InteropServices;

namespace Bloxstrap.Utility
{
    public static class GraphicsCards
    {
        private const int HighPerformance = 2;
        private const uint Software = 2;

        // asks windows for the cards, strongest first. same order it uses for the gpu setting
        public static List<string> Find()
        {
            var cards = new List<string>();
            IFactory? factory = null;

            try
            {
                var id = typeof(IFactory).GUID;
                if (CreateDXGIFactory1(ref id, out factory) < 0 || factory is null)
                    return cards;

                var adapterId = typeof(IAdapter).GUID;
                for (uint i = 0; factory.EnumAdapterByGpuPreference(i, HighPerformance, ref adapterId, out var adapter) >= 0; i++)
                {
                    try
                    {
                        if (adapter.GetDesc1(out var info) < 0 || (info.Flags & Software) != 0)
                            continue;

                        string name = info.Name.Trim();
                        if (name.Length > 0 && !cards.Contains(name))
                            cards.Add(name);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(adapter);
                    }
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("GraphicsCards", $"Couldn't list the graphics cards: {ex.Message}");
            }
            finally
            {
                if (factory is not null)
                    Marshal.ReleaseComObject(factory);
            }

            return cards;
        }

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid id, out IFactory? factory);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterInfo
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
            public uint VendorId, DeviceId, SubSysId, Revision;
            public nuint VideoMemory, SystemMemory, SharedMemory;
            public uint LuidLow;
            public int LuidHigh;
            public uint Flags;
        }

        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAdapter
        {
            void Skip1(); void Skip2(); void Skip3(); void Skip4(); void Skip5(); void Skip6(); void Skip7();
            [PreserveSig] int GetDesc1(out AdapterInfo info);
        }

        // the skips keep GetDesc1 and the other one in their right slots, dont delete em
        [ComImport, Guid("c1b6694f-ff09-44a9-b03c-77900a0a1d17"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFactory
        {
            void Skip1(); void Skip2(); void Skip3(); void Skip4(); void Skip5(); void Skip6(); void Skip7(); void Skip8();
            void Skip9(); void Skip10(); void Skip11(); void Skip12(); void Skip13(); void Skip14(); void Skip15(); void Skip16();
            void Skip17(); void Skip18(); void Skip19(); void Skip20(); void Skip21(); void Skip22(); void Skip23(); void Skip24();
            void Skip25(); void Skip26();
            [PreserveSig] int EnumAdapterByGpuPreference(uint index, int preference, ref Guid id, out IAdapter adapter);
        }
    }
}
