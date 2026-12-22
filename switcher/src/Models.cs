using System;
using System.Collections.Generic;

namespace MuseAccountSwitcher
{
    public sealed class AccountRecord
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string UserId { get; set; }
        public string CreatedUtc { get; set; }
        public string LastUsedUtc { get; set; }
        public string LastSnapshotUtc { get; set; }
        public int ColorIndex { get; set; }
    }

    public sealed class SwitcherState
    {
        public int Version { get; set; }
        public string ActiveAccountId { get; set; }
        public List<AccountRecord> Accounts { get; set; }

        public SwitcherState()
        {
            Version = 1;
            Accounts = new List<AccountRecord>();
        }
    }

    public sealed class LiveInfo
    {
        public string UserId { get; set; }
        public bool HasNativeToken { get; set; }
        public bool HasAuthenticatedFlag { get; set; }
        public bool IsSignedIn
        {
            get
            {
                return HasNativeToken && HasAuthenticatedFlag && IsValidUserId(UserId);
            }
        }

        public static bool IsValidUserId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length < 5)
            {
                return false;
            }
            bool nonZero = false;
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < '0' || value[i] > '9')
                {
                    return false;
                }
                if (value[i] != '0')
                {
                    nonZero = true;
                }
            }
            return nonZero;
        }
    }

    public sealed class SwitchOutcome
    {
        public bool Success { get; set; }
        public bool AlreadyRunning { get; set; }
        public bool SwitchedProfile { get; set; }
        public string Message { get; set; }
    }

    public sealed class AddOutcome
    {
        public bool Success { get; set; }
        public bool AlreadyExisted { get; set; }
        public AccountRecord Account { get; set; }
        public string Message { get; set; }
    }

    public static class AppConstants
    {
        public const string PackageFamilyName = "Facebook.Muse_8xx8rvfyw5nnt";
        public const string AppUserModelId = PackageFamilyName + "!App";
        public const string NativeCredentialAccount = "native_credentials_v1";
    }
}
