using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Core.Abstractions;

public interface ICpuIdentityProvider
{
    CpuIdentitySnapshot ReadIdentity();
}
