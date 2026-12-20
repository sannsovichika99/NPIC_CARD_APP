using System;
using System.Security.Cryptography;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// "Remember password" of the Sign In window: the password of <see cref="UserDatabase.LastUsername"/>, kept in
    /// <see cref="UserDatabase.RememberedPassword"/> encrypted with Windows DPAPI (this Windows user on this PC only). The user
    /// name is part of the entropy, so a saved password only opens for the user it was saved for. Never saves the file.
    /// </summary>
    public static class SavedPassword
    {
        /// <summary>The remembered password of <see cref="UserDatabase.LastUsername"/>, or "" when none can be read.</summary>
        public static string Read(UserDatabase users)
        {
            if (users == null || string.IsNullOrEmpty(users.RememberedPassword) || string.IsNullOrEmpty(users.LastUsername))
                return "";
            try
            {
                byte[] plain = ProtectedData.Unprotect(Convert.FromBase64String(users.RememberedPassword),
                    Entropy(users.LastUsername), DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception ex) when (ex is CryptographicException || ex is FormatException)
            {
                return "";   // saved by another Windows user / PC, or for another user name
            }
        }

        /// <summary>Remembers <paramref name="password"/> for <paramref name="username"/> (also set as the last user name).</summary>
        public static void Write(UserDatabase users, string username, string password)
        {
            users.LastUsername = username;
            users.RememberedPassword = string.IsNullOrEmpty(password) ? "" : Convert.ToBase64String(
                ProtectedData.Protect(Encoding.UTF8.GetBytes(password), Entropy(username), DataProtectionScope.CurrentUser));
        }

        public static void Clear(UserDatabase users)
        {
            users.RememberedPassword = "";
        }

        /// <summary>True when a password is remembered for <paramref name="account"/>.</summary>
        public static bool IsRememberedFor(UserDatabase users, UserAccount account)
        {
            return account != null && string.Equals(users.LastUsername, account.Username, StringComparison.OrdinalIgnoreCase) &&
                   Read(users).Length > 0;
        }

        private static byte[] Entropy(string username)
        {
            return Encoding.UTF8.GetBytes("NPIC_CARD_APP.SignIn." + (username ?? "").Trim().ToLowerInvariant());
        }
    }
}
