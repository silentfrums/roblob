namespace Bloxstrap.Enums
{
    public enum GpuPreference
    {
        [EnumName(FromTranslation = "Common.SystemDefault")]
        Default,

        [EnumName(StaticName = "Dedicated GPU (High Performance)")]
        DedicatedGpu,

        [EnumName(StaticName = "CPU (Integrated Graphics / Power Saving)")]
        Cpu,

        [EnumName(StaticName = "CPU (Software Rasterizer / WARP)")]
        CpuWarp
    }
}
