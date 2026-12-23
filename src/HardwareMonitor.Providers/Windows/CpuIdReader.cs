using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Runtime.Versioning;
using System.Text;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

[SupportedOSPlatform("windows")]
public sealed class CpuIdReader : ICpuIdentityProvider
{
    private const int RelationProcessorCore = 0;

    public CpuIdentitySnapshot ReadIdentity()
    {
        var cores = ReadCoreTopology();
        var logicalProcessors = Environment.ProcessorCount;
        var physicalCores = cores.Count > 0 ? cores.Count : logicalProcessors;
        var pCores = cores.Count(c => c.CoreClass == "P-Core");
        var eCores = cores.Count(c => c.CoreClass == "E-Core");
        var isHybrid = pCores > 0 && eCores > 0;

        if (!X86Base.IsSupported)
        {
            return new CpuIdentitySnapshot
            {
                Vendor = "Unknown",
                BrandName = RuntimeInformation.ProcessArchitecture.ToString(),
                Architecture = RuntimeInformation.OSArchitecture.ToString(),
                Family = 0,
                Model = 0,
                Stepping = 0,
                ProcessorSignatureHex = "N/A",
                PhysicalCores = physicalCores,
                LogicalProcessors = logicalProcessors,
                PerformanceCoreCount = pCores,
                EfficiencyCoreCount = eCores,
                IsHybrid = isHybrid,
                Caches = [],
                InstructionSets = [],
                Cores = cores,
                Note = "Processor identification is not supported on this architecture.",
            };
        }

        var (maxLeaf, ebx0, ecx0, edx0) = X86Base.CpuId(0, 0);
        var vendor = DecodeString(ebx0, edx0, ecx0);

        var (maxExtLeafRaw, _, _, _) = X86Base.CpuId(unchecked((int)0x80000000), 0);
        var maxExtLeaf = unchecked((uint)maxExtLeafRaw);

        var brandName = ReadBrandName(maxExtLeaf);

        var (eax1, _, ecx1, edx1) = X86Base.CpuId(1, 0);
        var stepping = eax1 & 0xF;
        var baseModel = (eax1 >> 4) & 0xF;
        var baseFamily = (eax1 >> 8) & 0xF;
        var extModel = (eax1 >> 16) & 0xF;
        var extFamily = (eax1 >> 20) & 0xFF;
        var family = baseFamily == 0xF ? baseFamily + extFamily : baseFamily;
        var model = baseFamily is 0x6 or 0xF ? (extModel << 4) + baseModel : baseModel;
        var signatureHex = $"0x{unchecked((uint)eax1):X8}";

        int? baseClockMhz = null;
        int? maxTurboClockMhz = null;
        int? busClockMhz = null;
        if (maxLeaf >= 0x16)
        {
            var (baseFreq, maxFreq, busFreq, _) = X86Base.CpuId(0x16, 0);
            if (baseFreq > 0) baseClockMhz = baseFreq;
            if (maxFreq > 0) maxTurboClockMhz = maxFreq;
            if (busFreq > 0) busClockMhz = busFreq;
        }

        var caches = ReadCaches(vendor, maxLeaf, maxExtLeaf);
        var (instructionSets, virtualizationSupported) = ReadInstructionSets(
            vendor, maxLeaf, maxExtLeaf, ecx1, edx1);

        var architecture = isHybrid
            ? $"x86-64 (Hybrid {pCores}P + {eCores}E)"
            : "x86-64";

        return new CpuIdentitySnapshot
        {
            Vendor = string.IsNullOrWhiteSpace(vendor) ? "Unknown" : vendor,
            BrandName = string.IsNullOrWhiteSpace(brandName) ? "x86-64 Processor" : brandName,
            Architecture = architecture,
            Family = family,
            Model = model,
            Stepping = stepping,
            ProcessorSignatureHex = signatureHex,
            PhysicalCores = physicalCores,
            LogicalProcessors = logicalProcessors,
            PerformanceCoreCount = pCores,
            EfficiencyCoreCount = eCores,
            IsHybrid = isHybrid,
            BaseClockMhz = baseClockMhz,
            MaxTurboClockMhz = maxTurboClockMhz,
            BusClockMhz = busClockMhz,
            VirtualizationSupported = virtualizationSupported,
            Caches = caches,
            InstructionSets = instructionSets,
            Cores = cores,
            Note = "Source: processor identification instructions and OS topology data.",
        };
    }

    private static string ReadBrandName(uint maxExtLeaf)
    {
        if (maxExtLeaf < 0x80000004)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(48);
        for (uint leaf = 0x80000002; leaf <= 0x80000004; leaf++)
        {
            var (a, b, c, d) = X86Base.CpuId(unchecked((int)leaf), 0);
            builder.Append(DecodeString(a, b, c, d));
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static IReadOnlyList<CpuCacheInfo> ReadCaches(string vendor, int maxLeaf, uint maxExtLeaf)
    {
        var leaf = -1;
        if (vendor.Contains("AMD", StringComparison.OrdinalIgnoreCase) && maxExtLeaf >= 0x8000001D)
        {
            leaf = unchecked((int)0x8000001D);
        }
        else if (maxLeaf >= 0x04)
        {
            leaf = 0x04;
        }

        if (leaf == -1)
        {
            return [];
        }

        var caches = new List<CpuCacheInfo>();
        for (var sub = 0; sub < 16; sub++)
        {
            var (a, b, c, _) = X86Base.CpuId(leaf, sub);
            var cacheTypeCode = a & 0x1F;
            if (cacheTypeCode == 0)
            {
                break;
            }

            var level = (a >> 5) & 0x7;
            var ways = ((b >> 22) & 0x3FF) + 1;
            var partitions = ((b >> 12) & 0x3FF) + 1;
            var lineSize = (b & 0xFFF) + 1;
            var sets = unchecked((uint)c) + 1L;
            var sizeBytes = ways * partitions * lineSize * sets;
            var sharedThreads = ((a >> 14) & 0xFFF) + 1;

            var cacheType = cacheTypeCode switch
            {
                1 => "Data",
                2 => "Instruction",
                3 => "Unified",
                _ => "Other",
            };

            caches.Add(new CpuCacheInfo
            {
                Level = level,
                CacheType = cacheType,
                SizeKilobytes = sizeBytes / 1024,
                Ways = ways,
                LineSizeBytes = lineSize,
                SharedByThreads = sharedThreads,
            });
        }

        return caches;
    }

    private static (IReadOnlyList<string> Flags, bool Virtualization) ReadInstructionSets(
        string vendor,
        int maxLeaf,
        uint maxExtLeaf,
        int ecx1,
        int edx1)
    {
        var flags = new List<string>();

        static bool HasBit(int reg, int bit) => (reg & (1 << bit)) != 0;

        if (HasBit(edx1, 23)) flags.Add("MMX");
        if (HasBit(edx1, 25)) flags.Add("SSE");
        if (HasBit(edx1, 26)) flags.Add("SSE2");
        if (HasBit(ecx1, 0)) flags.Add("SSE3");
        if (HasBit(ecx1, 9)) flags.Add("SSSE3");
        if (HasBit(ecx1, 19)) flags.Add("SSE4.1");
        if (HasBit(ecx1, 20)) flags.Add("SSE4.2");
        if (HasBit(ecx1, 12)) flags.Add("FMA3");
        if (HasBit(ecx1, 25)) flags.Add("AES");
        if (HasBit(ecx1, 28)) flags.Add("AVX");
        if (HasBit(ecx1, 29)) flags.Add("F16C");
        if (HasBit(ecx1, 30)) flags.Add("RDRAND");

        var vmx = HasBit(ecx1, 5);
        var svm = false;

        if (maxLeaf >= 7)
        {
            var (eax7, ebx7, ecx7, edx7) = X86Base.CpuId(7, 0);
            if (HasBit(ebx7, 3)) flags.Add("BMI1");
            if (HasBit(ebx7, 5)) flags.Add("AVX2");
            if (HasBit(ebx7, 8)) flags.Add("BMI2");
            if (HasBit(ebx7, 16)) flags.Add("AVX-512F");
            if (HasBit(ebx7, 18)) flags.Add("RDSEED");
            if (HasBit(ebx7, 19)) flags.Add("ADX");
            if (HasBit(ebx7, 29)) flags.Add("SHA");
            if (HasBit(ecx7, 1)) flags.Add("AVX-512 VBMI");

            if (eax7 >= 1)
            {
                var (eax7Sub1, _, _, _) = X86Base.CpuId(7, 1);
                if (HasBit(eax7Sub1, 4)) flags.Add("AVX-VNNI");
            }

            _ = edx7;
        }

        if (maxExtLeaf >= 0x80000001)
        {
            var (_, _, ecxExt, edxExt) = X86Base.CpuId(unchecked((int)0x80000001), 0);
            if (HasBit(edxExt, 29)) flags.Add("x86-64");
            if (HasBit(ecxExt, 2)) svm = true;
        }

        var virtualization = vmx || svm;
        if (vmx && vendor.Contains("Intel", StringComparison.OrdinalIgnoreCase))
        {
            flags.Add("VT-x");
        }
        else if (svm)
        {
            flags.Add("AMD-V");
        }

        return (flags, virtualization);
    }

    private static IReadOnlyList<CpuCoreTopology> ReadCoreTopology()
    {
        try
        {
            var length = 0;
            NativeMethods.GetLogicalProcessorInformationEx(RelationProcessorCore, IntPtr.Zero, ref length);
            if (length <= 0)
            {
                return [];
            }

            var buffer = Marshal.AllocHGlobal(length);
            try
            {
                if (!NativeMethods.GetLogicalProcessorInformationEx(RelationProcessorCore, buffer, ref length))
                {
                    return [];
                }

                var rawCores = new List<(byte EfficiencyClass, List<int> Threads)>();
                var offset = 0;
                while (offset < length)
                {
                    var ptr = buffer + offset;
                    var relationship = Marshal.ReadInt32(ptr);
                    var size = Marshal.ReadInt32(ptr + 4);
                    if (size <= 0)
                    {
                        break;
                    }

                    if (relationship == RelationProcessorCore)
                    {
                        var efficiencyClass = Marshal.ReadByte(ptr + 9);
                        var groupCount = (ushort)Marshal.ReadInt16(ptr + 30);
                        var threads = new List<int>();

                        // Each GROUP_AFFINITY entry is 16 bytes (8-byte KAFFINITY mask, 2-byte Group, 6-byte Reserved).
                        for (var g = 0; g < groupCount; g++)
                        {
                            var affinityPtr = ptr + 32 + g * 16;
                            var mask = (ulong)Marshal.ReadInt64(affinityPtr);
                            var group = (ushort)Marshal.ReadInt16(affinityPtr + 8);
                            var baseIndex = group * 64;
                            for (var bit = 0; bit < 64; bit++)
                            {
                                if ((mask & (1UL << bit)) != 0)
                                {
                                    threads.Add(baseIndex + bit);
                                }
                            }
                        }

                        rawCores.Add((efficiencyClass, threads));
                    }

                    offset += size;
                }

                if (rawCores.Count == 0)
                {
                    return [];
                }

                var maxEff = rawCores.Max(c => c.EfficiencyClass);
                var minEff = rawCores.Min(c => c.EfficiencyClass);
                var isHybrid = maxEff > minEff;

                var result = new List<CpuCoreTopology>(rawCores.Count);
                var pIndex = 1;
                var eIndex = 1;
                for (var i = 0; i < rawCores.Count; i++)
                {
                    var (eff, threads) = rawCores[i];
                    string coreClass;
                    string label;
                    if (isHybrid)
                    {
                        if (eff == maxEff)
                        {
                            coreClass = "P-Core";
                            label = $"P-Core #{pIndex++}";
                        }
                        else
                        {
                            coreClass = "E-Core";
                            label = $"E-Core #{eIndex++}";
                        }
                    }
                    else
                    {
                        coreClass = "Core";
                        label = $"Core #{i + 1}";
                    }

                    result.Add(new CpuCoreTopology
                    {
                        CoreIndex = i + 1,
                        Label = label,
                        CoreClass = coreClass,
                        LogicalProcessorIndices = threads,
                    });
                }

                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            return [];
        }
    }

    private static string DecodeString(params int[] registers)
    {
        var bytes = new byte[registers.Length * 4];
        for (var i = 0; i < registers.Length; i++)
        {
            BitConverter.TryWriteBytes(bytes.AsSpan(i * 4, 4), registers[i]);
        }

        return Encoding.ASCII.GetString(bytes).TrimEnd('\0', ' ');
    }

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetLogicalProcessorInformationEx(
            int relationshipType,
            IntPtr buffer,
            ref int returnedLength);
    }
}
