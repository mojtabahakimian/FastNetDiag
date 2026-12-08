using System.Security.Principal;
using FastNetDiag.Models;

namespace FastNetDiag.Services;

public static class PrivilegeService
{
    public static PrivilegeState GetCurrent()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)
            ? PrivilegeState.Administrator : PrivilegeState.Standard;
    }
}
