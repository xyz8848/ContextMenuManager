using Microsoft.Win32;
using System;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;

namespace BluePointLilac.Methods
{
    /// <summary>临时获取TrustedInstaller保护注册表项权限的工具</summary>
    /// <remarks>仅在写入操作确实被拒绝时才接管所有权，操作完成后恢复原所有者与DACL，不再永久改写系统键ACL</remarks>
    public class RegTrustedInstaller
    {
        static class NativeMethod
        {
            public const string TakeOwnership = "SeTakeOwnershipPrivilege";
            public const string Restore = "SeRestorePrivilege";
            private const int ERROR_NOT_ALL_ASSIGNED = 1300;

            [StructLayout(LayoutKind.Sequential)]
            public struct LUID
            {
                public int lowPart;
                public int highPart;
            }

            [StructLayout(LayoutKind.Sequential)]
            public struct LUID_AND_ATTRIBUTES
            {
                public LUID Luid;
                public int Attributes;
            }

            [StructLayout(LayoutKind.Sequential)]
            public struct TOKEN_PRIVILEGES
            {
                public int PrivilegeCount;
                [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
                public LUID_AND_ATTRIBUTES[] Privileges;
            }

            [Flags]
            public enum PrivilegeAttributes
            {
                /// <summary>特权被禁用.</summary>
                Disabled = 0,
                /// <summary>默认特权.</summary>
                EnabledByDefault = 1,
                /// <summary>特权被激活.</summary>
                Enabled = 2,
                /// <summary>特权被废除.</summary>
                Removed = 4,
                /// <summary>用于访问对象或服务的特权.</summary>
                UsedForAccess = -2147483648
            }

            [Flags]
            public enum TokenAccessRights
            {
                /// <summary>向进程附加主令牌的权限.</summary>
                AssignPrimary = 0,
                /// <summary>复制访问令牌的权利.</summary>
                Duplicate = 1,
                /// <summary>向进程附加模拟访问令牌的权利.</summary>
                Impersonate = 4,
                /// <summary>查询访问令牌的权利.</summary>
                Query = 8,
                /// <summary>有权查询访问令牌的来源.</summary>
                QuerySource = 16,
                /// <summary>启用或禁用访问令牌中的特权的权限.</summary>
                AdjustPrivileges = 32,
                /// <summary>调整访问令牌中的组属性的权限.</summary>
                AdjustGroups = 64,
                /// <summary>更改访问令牌的默认所有者、主组或DACL的权限.</summary>
                AdjustDefault = 128,
                /// <summary>正确调整访问令牌的会话ID.</summary>
                AdjustSessionId = 256,
                /// <summary>为令牌组合所有可能的访问权限.</summary>
                AllAccess = AccessTypeMasks.StandardRightsRequired | AssignPrimary | Duplicate | Impersonate
                            | Query | QuerySource | AdjustPrivileges | AdjustGroups | AdjustDefault | AdjustSessionId,
                /// <summary>结合需要阅读的标准权利</summary>
                Read = AccessTypeMasks.StandardRightsRead | Query,
                /// <summary>组合了写入所需的标准权限</summary>
                Write = AccessTypeMasks.StandardRightsWrite | AdjustPrivileges | AdjustGroups | AdjustDefault,
                /// <summary>合并执行所需的标准权限</summary>
                Execute = AccessTypeMasks.StandardRightsExecute | Impersonate
            }

            [Flags]
            private enum AccessTypeMasks
            {
                Delete = 65536,
                ReadControl = 131072,
                WriteDAC = 262144,
                WriteOwner = 524288,
                Synchronize = 1048576,
                StandardRightsRequired = 983040,
                StandardRightsRead = ReadControl,
                StandardRightsWrite = ReadControl,
                StandardRightsExecute = ReadControl,
                StandardRightsAll = 2031616,
                SpecificRightsAll = 65535
            }

            [DllImport("advapi32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool AdjustTokenPrivileges([In] IntPtr accessTokenHandle, [In] bool disableAllPrivileges,
                [In] ref TOKEN_PRIVILEGES newState, [In] int bufferLength, [In] IntPtr previousState, [In] IntPtr returnLength);

            [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool LookupPrivilegeValue([In] string systemName, [In] string name, [In, Out] ref LUID luid);

            [DllImport("advapi32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool OpenProcessToken([In] IntPtr processHandle, [In] TokenAccessRights desiredAccess, out IntPtr tokenHandle);

            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern IntPtr GetCurrentProcess();

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool CloseHandle([In] IntPtr hObject);

            public static bool TrySetPrivilege(string sPrivilege, bool enablePrivilege)
            {
                if(!OpenProcessToken(GetCurrentProcess(), TokenAccessRights.Query | TokenAccessRights.AdjustPrivileges, out IntPtr processToken))
                    return false;
                try
                {
                    LUID luid = new LUID();
                    if(!LookupPrivilegeValue(null, sPrivilege, ref luid)) return false;

                    TOKEN_PRIVILEGES newTP = new TOKEN_PRIVILEGES();
                    newTP.PrivilegeCount = 1;
                    newTP.Privileges = new LUID_AND_ATTRIBUTES[64];
                    newTP.Privileges[0].Luid = luid;
                    newTP.Privileges[0].Attributes = (int)(enablePrivilege ? PrivilegeAttributes.Enabled : PrivilegeAttributes.Disabled);

                    if(!AdjustTokenPrivileges(processToken, false, ref newTP, 0, IntPtr.Zero, IntPtr.Zero))
                        return false;
                    //返回 true 但 GetLastError 为 ERROR_NOT_ALL_ASSIGNED 说明当前令牌中不存在该特权
                    return Marshal.GetLastWin32Error() != ERROR_NOT_ALL_ASSIGNED;
                }
                finally
                {
                    CloseHandle(processToken);
                }
            }
        }

        private static readonly object PrivilegeLock = new object();
        private static int privilegeRefCount;
        private static bool takeOwnershipEnabled;
        private static bool restoreEnabled;

        /// <summary>判断异常是否为权限不足</summary>
        internal static bool IsAccessDenied(Exception ex)
        {
            return ex is UnauthorizedAccessException || ex is SecurityException;
        }

        private static void AcquirePrivileges()
        {
            lock(PrivilegeLock)
            {
                if(privilegeRefCount == 0)
                {
                    if(!NativeMethod.TrySetPrivilege(NativeMethod.TakeOwnership, true))
                        throw new PrivilegeNotHeldException(NativeMethod.TakeOwnership);
                    if(!NativeMethod.TrySetPrivilege(NativeMethod.Restore, true))
                    {
                        NativeMethod.TrySetPrivilege(NativeMethod.TakeOwnership, false);
                        throw new PrivilegeNotHeldException(NativeMethod.Restore);
                    }
                    takeOwnershipEnabled = true;
                    restoreEnabled = true;
                }
                privilegeRefCount++;
            }
        }

        private static void ReleasePrivileges()
        {
            lock(PrivilegeLock)
            {
                if(privilegeRefCount <= 0) return;
                privilegeRefCount--;
                if(privilegeRefCount > 0) return;
                if(restoreEnabled)
                {
                    NativeMethod.TrySetPrivilege(NativeMethod.Restore, false);
                    restoreEnabled = false;
                }
                if(takeOwnershipEnabled)
                {
                    NativeMethod.TrySetPrivilege(NativeMethod.TakeOwnership, false);
                    takeOwnershipEnabled = false;
                }
            }
        }

        /// <summary>临时接管注册表项所有权的操作范围，Dispose时恢复原所有者与DACL</summary>
        public sealed class OwnershipScope : IDisposable
        {
            private readonly string regPath;
            private readonly WindowsIdentity identity;
            private readonly SecurityIdentifier originalOwner;
            private readonly RegistryAccessRule grantedRule;
            private bool restored;

            internal OwnershipScope(string regPath, WindowsIdentity identity, SecurityIdentifier originalOwner, RegistryAccessRule grantedRule)
            {
                this.regPath = regPath;
                this.identity = identity;
                this.originalOwner = originalOwner;
                this.grantedRule = grantedRule;
            }

            /// <summary>最近一次恢复失败的原因；恢复成功时为null</summary>
            public Exception RestoreError { get; private set; }

            /// <summary>恢复原所有者与DACL并释放特权，可重复调用</summary>
            /// <returns>恢复成功返回true；失败时返回false且RestoreError记录原因</returns>
            public bool Restore()
            {
                if(restored) return RestoreError == null;
                restored = true;
                try
                {
                    RegistryRights rights = RegistryRights.TakeOwnership | RegistryRights.ChangePermissions | RegistryRights.ReadPermissions;
                    using(RegistryKey key = RegistryEx.GetRegistryKey(regPath, RegistryKeyPermissionCheck.ReadWriteSubTree, rights))
                    {
                        if(key == null)
                        {
                            RestoreError = new InvalidOperationException("Cannot open registry key to restore permissions: " + regPath);
                            return false;
                        }
                        RegistrySecurity security = key.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
                        security.RemoveAccessRuleSpecific(grantedRule);
                        security.SetOwner(originalOwner);
                        key.SetAccessControl(security);
                    }
                    RestoreError = null;
                    return true;
                }
                catch(Exception ex)
                {
                    //不静默吞掉：交由调用方决定告警或抛出，避免系统键ACL悄悄停留在提权后的状态
                    RestoreError = ex;
                    return false;
                }
                finally
                {
                    identity?.Dispose();
                    ReleasePrivileges();
                }
            }

            public void Dispose() => Restore();
        }

        /// <summary>临时取得指定注册表项的所有权和完全控制权限，Dispose时恢复原权限</summary>
        /// <remarks>仅作用于目标项本身，不递归修改子项</remarks>
        public static OwnershipScope TakeOwnership(string regPath)
        {
            if(string.IsNullOrWhiteSpace(regPath)) throw new ArgumentException("Registry path is empty.", nameof(regPath));
            AcquirePrivileges();
            WindowsIdentity id = null;
            RegistryKey key = null;
            try
            {
                id = WindowsIdentity.GetCurrent();
                key = RegistryEx.GetRegistryKey(regPath, RegistryKeyPermissionCheck.ReadWriteSubTree,
                    RegistryRights.TakeOwnership | RegistryRights.ReadPermissions);
                if(key == null) throw new InvalidOperationException("Failed to open registry key: " + regPath);
                RegistrySecurity security = key.GetAccessControl(AccessControlSections.Owner);
                SecurityIdentifier owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
                if(owner == null) throw new InvalidOperationException("Failed to read registry owner: " + regPath);

                //先成为所有者，才能修改DACL
                security.SetOwner(id.User);
                key.SetAccessControl(security);
                key.Close();
                key = null;

                key = RegistryEx.GetRegistryKey(regPath, RegistryKeyPermissionCheck.ReadWriteSubTree,
                    RegistryRights.ChangePermissions | RegistryRights.ReadPermissions);
                if(key == null) throw new InvalidOperationException("Failed to reopen registry key: " + regPath);
                security = key.GetAccessControl(AccessControlSections.Access);
                RegistryAccessRule rule = new RegistryAccessRule(id.User, RegistryRights.FullControl,
                    InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow);
                security.AddAccessRule(rule);
                key.SetAccessControl(security);
                return new OwnershipScope(regPath, id, owner, rule);
            }
            catch
            {
                id?.Dispose();
                ReleasePrivileges();
                throw;
            }
            finally
            {
                key?.Close();
            }
        }

        /// <summary>执行注册表写入操作，仅在权限被拒绝时临时接管目标项权限后重试</summary>
        public static void ExecuteWithFullControl(string regPath, Action action)
        {
            if(action == null) throw new ArgumentNullException(nameof(action));
            try
            {
                action();
            }
            catch(Exception ex) when(IsAccessDenied(ex))
            {
                using(OwnershipScope scope = TakeOwnership(regPath))
                {
                    Exception actionError = null;
                    try
                    {
                        action();
                    }
                    catch(Exception error)
                    {
                        actionError = error;
                    }
                    //先显式恢复权限并检查结果，再决定抛出操作失败还是权限恢复失败
                    if(!scope.Restore())
                    {
                        InvalidOperationException restoreError = new InvalidOperationException(
                            "Failed to restore registry permissions: " + regPath, scope.RestoreError);
                        if(actionError != null) throw new AggregateException(actionError, restoreError);
                        throw restoreError;
                    }
                    if(actionError != null) ExceptionDispatchInfo.Capture(actionError).Throw();
                }
            }
        }
    }
}
