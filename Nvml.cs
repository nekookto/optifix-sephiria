using System;
using System.Runtime.InteropServices;

namespace PowerSaver
{
    /// <summary>
    /// Reads board power, load and clocks from NVIDIA's driver library (nvml.dll, shipped with every
    /// NVIDIA driver). Silently unavailable on AMD/Intel or if the library can't be loaded.
    /// </summary>
    internal static class Nvml
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Utilization { public uint Gpu, Memory; }

        [DllImport("nvml.dll", EntryPoint = "nvmlInit_v2")] private static extern int Init();
        [DllImport("nvml.dll", EntryPoint = "nvmlShutdown")] private static extern int ShutdownNative();
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetCount_v2")] private static extern int GetCount(out uint count);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")] private static extern int GetHandle(uint index, out IntPtr device);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetPowerUsage")] private static extern int GetPower(IntPtr device, out uint milliwatts);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetUtilizationRates")] private static extern int GetUtilization(IntPtr device, out Utilization rates);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetClockInfo")] private static extern int GetClock(IntPtr device, int type, out uint mhz);

        internal struct Sample
        {
            internal float Watts;
            internal uint Load, MemoryLoad, CoreMhz, MemoryMhz;
        }

        private static bool tried, ready;
        private static IntPtr device;

        internal static bool Available => EnsureReady();

        private static bool EnsureReady()
        {
            if (tried) return ready;
            tried = true;
            try
            {
                if (Init() != 0) return false;
                // Laptops have exactly one NVIDIA GPU; on desktops with several, the first is the usual display GPU.
                if (GetCount(out uint count) != 0 || count == 0 || GetHandle(0, out device) != 0) { ShutdownNative(); return false; }
                ready = GetPower(device, out _) == 0;
                if (!ready) ShutdownNative();
            }
            catch (Exception) { ready = false; } // DllNotFoundException / EntryPointNotFoundException on non-NVIDIA systems
            return ready;
        }

        internal static bool TryRead(out Sample sample)
        {
            sample = default;
            if (!EnsureReady()) return false;
            try
            {
                if (GetPower(device, out uint mw) != 0) return false;
                sample.Watts = mw / 1000f;
                if (GetUtilization(device, out var rates) == 0) { sample.Load = rates.Gpu; sample.MemoryLoad = rates.Memory; }
                GetClock(device, 0, out sample.CoreMhz);
                GetClock(device, 2, out sample.MemoryMhz);
                return true;
            }
            catch (Exception) { return false; }
        }

        internal static string Text()
        {
            if (!TryRead(out var s)) return null;
            return $"NVIDIA GPU {s.Watts:0.0} W, load {s.Load}%, {s.CoreMhz}/{s.MemoryMhz} MHz";
        }

        internal static void Shutdown()
        {
            if (!ready) return;
            try { ShutdownNative(); } catch { }
            ready = false;
            tried = false;
        }
    }
}
