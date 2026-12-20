using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Users &amp; Permissions, managed from Card Studio Admin (ADMIN_CARD) with the signed commands
    /// <see cref="AdminProtocol.Users"/> (read) and <see cref="AdminProtocol.UserSet"/> (one change). Shared by both projects
    /// (ADMIN_CARD links this file), so both sides read and write the same JSON.
    ///
    ///   change ("a" of userset):  {"op":"add","u":"dara","n":"Dara","r":"Member","ph":"…","ps":"…","pi":120000}
    ///                             {"op":"edit","u":"dara","n":"Dara","r":"Admin","d":false[,"ph","ps","pi" = new password]}
    ///                             {"op":"delete","u":"dara"}
    ///                             {"op":"perms","p":["PrintCards","EditPhotos"]}
    ///                             {"op":"userperms","u":"dara","own":true,"p":["PrintCards"]}   (own false = Member Permissions)
    ///   reply "data":             {"me":"dara","perms":[…],"users":[{"u","n","r","d","last"[,"own":true,"p":[…]]}…],"more":0}
    ///
    /// The password never travels: ADMIN_CARD sends its salted PBKDF2 hash (<see cref="UserDatabase.SetPassword"/>), and the
    /// reply never contains a hash. Card Studio runs the change on the user list it has open (<see cref="Run"/>), so the
    /// change is never lost to a later save of that list. Messages are English: they are read in ADMIN_CARD.
    /// </summary>
    public static class UserAdmin
    {
        public const string OpAdd = "add", OpEdit = "edit", OpDelete = "delete", OpPermissions = "perms", OpUserPermissions = "userperms";

        /// <summary>Most bytes of user data in one reply, so it fits one datagram with the status.</summary>
        private const int MaxDataBytes = 9000;
        private const int MaxNameLength = 60;

        private static JavaScriptSerializer Json()
        {
            return new JavaScriptSerializer { MaxJsonLength = AdminProtocol.MaxPacketBytes * 2 };
        }

        // ===================== ADMIN_CARD: build a change =====================

        /// <param name="password">Account whose PasswordHash / Salt / Iterations are sent; null = no password (edit: keep it).</param>
        public static string AddOp(string username, string displayName, UserRole role, UserAccount password)
        {
            var op = new Dictionary<string, object>
            {
                { "op", OpAdd }, { "u", username.Trim() }, { "n", Clip(displayName) }, { "r", role.ToString() }
            };
            AddPassword(op, password);
            return Json().Serialize(op);
        }

        public static string EditOp(string username, string displayName, UserRole role, bool disabled, UserAccount password)
        {
            var op = new Dictionary<string, object>
            {
                { "op", OpEdit }, { "u", username }, { "n", Clip(displayName) }, { "r", role.ToString() }, { "d", disabled }
            };
            AddPassword(op, password);
            return Json().Serialize(op);
        }

        public static string DeleteOp(string username)
        {
            return Json().Serialize(new Dictionary<string, object> { { "op", OpDelete }, { "u", username } });
        }

        public static string PermissionsOp(IEnumerable<Permission> permissions)
        {
            return Json().Serialize(new Dictionary<string, object>
            {
                { "op", OpPermissions }, { "p", permissions.Distinct().Select(p => p.ToString()).ToList() }
            });
        }

        /// <summary>Permissions of one user; <paramref name="permissions"/> null = back to the Member Permissions.</summary>
        public static string UserPermissionsOp(string username, IEnumerable<Permission> permissions)
        {
            return Json().Serialize(new Dictionary<string, object>
            {
                { "op", OpUserPermissions }, { "u", username }, { "own", permissions != null },
                { "p", permissions == null ? new List<string>() : permissions.Distinct().Select(p => p.ToString()).ToList() }
            });
        }

        /// <summary>Known permissions named in <paramref name="key"/> (a newer ADMIN_CARD's unknown ones are left out).</summary>
        private static List<Permission> ReadPermissions(Dictionary<string, object> d, string key)
        {
            var list = new List<Permission>();
            foreach (string name in AdminProtocol.Strings(d, key))
            {
                Permission p;
                if (Enum.TryParse(name, true, out p) && Enum.IsDefined(typeof(Permission), p) && !list.Contains(p)) list.Add(p);
            }
            return list;
        }

        /// <summary>A throwaway account holding the salted hash of <paramref name="password"/>, for <see cref="AddOp"/> / <see cref="EditOp"/>.</summary>
        public static UserAccount HashOf(string password)
        {
            var holder = new UserAccount();
            UserDatabase.SetPassword(holder, password);
            return holder;
        }

        private static void AddPassword(Dictionary<string, object> op, UserAccount password)
        {
            if (password == null) return;
            op["ph"] = password.PasswordHash;
            op["ps"] = password.PasswordSalt;
            op["pi"] = password.PasswordIterations;
        }

        // ===================== ADMIN_CARD: read a reply =====================

        /// <summary>The user list in a reply's "data", or null when there is none.</summary>
        public static RemoteUsers Parse(Dictionary<string, object> data)
        {
            if (data == null) return null;
            var result = new RemoteUsers
            {
                SignedIn = AdminProtocol.Str(data, "me") ?? "",
                More = (int)(AdminProtocol.Long(data, "more") ?? 0)
            };
            result.MemberPermissions.AddRange(ReadPermissions(data, "perms"));
            object list;
            if (data.TryGetValue("users", out list) && list is System.Collections.IEnumerable)
            {
                foreach (object item in (System.Collections.IEnumerable)list)
                {
                    var u = item as Dictionary<string, object>;
                    string username = AdminProtocol.Str(u, "u");
                    if (string.IsNullOrEmpty(username)) continue;
                    UserRole role;
                    result.Accounts.Add(new RemoteUser
                    {
                        Username = username,
                        DisplayName = AdminProtocol.Str(u, "n") ?? "",
                        Role = Enum.TryParse(AdminProtocol.Str(u, "r") ?? "", true, out role) ? role : UserRole.Member,
                        Disabled = AdminProtocol.Bool(u, "d"),
                        LastSignIn = AdminProtocol.Str(u, "last") ?? "",
                        Permissions = AdminProtocol.Bool(u, "own") ? ReadPermissions(u, "p") : null
                    });
                }
            }
            return result;
        }

        // ===================== Card Studio: run a change =====================

        /// <summary>
        /// Runs the change <paramref name="opJson"/> on <paramref name="db"/> (null = only read) and saves it; a change that
        /// cannot be saved is undone. Always returns the list as it is afterwards. Call it on the thread that owns
        /// <paramref name="db"/> (the UI thread).
        /// </summary>
        public static UserAdminResult Run(UserDatabase db, UserAccount signedIn, string opJson)
        {
            var result = new UserAdminResult();
            if (db == null)
            {
                result.Error = "Card Studio has no user list open.";
                return result;
            }
            if (opJson != null)
            {
                string done;
                Action undo;
                result.Error = Apply(db, opJson, out done, out undo);
                if (result.Error == null)
                {
                    try
                    {
                        db.Save();
                        result.Done = done;
                        result.Changed = true;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        undo();
                        result.Error = "The user list could not be saved on that PC: " + ex.Message;
                    }
                }
            }
            else
            {
                int admins = db.Accounts.Count(a => a.IsAdmin), members = db.Accounts.Count - admins;
                result.Done = admins + (admins == 1 ? " administrator · " : " administrators · ") +
                              members + (members == 1 ? " member." : " members.");
            }
            result.Users = Snapshot(db, signedIn);
            return result;
        }

        /// <summary>Runs one change (not saved). Null when done, with <paramref name="done"/> and how to <paramref name="undo"/> it.</summary>
        private static string Apply(UserDatabase db, string opJson, out string done, out Action undo)
        {
            done = null;
            undo = () => { };
            Dictionary<string, object> op;
            try { op = Json().DeserializeObject(opJson ?? "") as Dictionary<string, object>; }
            catch (ArgumentException) { op = null; }
            catch (InvalidOperationException) { op = null; }
            if (op == null) return "The change could not be read.";

            string kind = AdminProtocol.Str(op, "op");
            string username = (AdminProtocol.Str(op, "u") ?? "").Trim();
            UserAccount account = kind == OpPermissions ? null : db.Find(username);   // userperms names a user too
            string error;

            switch (kind)
            {
                case OpAdd:
                {
                    if (!UserDatabase.IsWellFormedUsername(username))
                        return "\"" + username + "\" cannot be a user name: 3 to 32 letters (a–z), digits, dots, dashes or underscores.";
                    if (account != null) return "The user name \"" + account.Username + "\" is taken already on that PC.";
                    UserRole role;
                    if ((error = ReadRole(op, out role)) != null) return error;
                    var added = new UserAccount
                    {
                        Username = username, DisplayName = Clip(AdminProtocol.Str(op, "n")), Role = role, Created = DateTime.Now
                    };
                    if (!ReadPassword(op, added)) return "The password is missing or damaged.";
                    db.Accounts.Add(added);
                    undo = () => db.Accounts.Remove(added);
                    done = "User " + username + " added as " + (role == UserRole.Admin ? "an Admin." : "a Member.");
                    return null;
                }

                case OpEdit:
                {
                    if (account == null) return "There is no user \"" + username + "\" on that PC.";
                    UserRole role;
                    if ((error = ReadRole(op, out role)) != null) return error;
                    bool disabled = AdminProtocol.Bool(op, "d");
                    bool losesAdmin = account.IsAdmin && !account.Disabled && (role != UserRole.Admin || disabled);
                    if (losesAdmin && db.ActiveAdminCount <= 1)
                        return account.Username + " is the only active administrator on that PC: make another user an Admin first.";

                    string oldName = account.DisplayName, oldHash = account.PasswordHash, oldSalt = account.PasswordSalt;
                    int oldIterations = account.PasswordIterations;
                    UserRole oldRole = account.Role;
                    bool oldDisabled = account.Disabled;
                    bool newPassword = op.ContainsKey("ph");
                    if (newPassword && !ReadPassword(op, account)) return "The new password is missing or damaged.";
                    account.DisplayName = Clip(AdminProtocol.Str(op, "n"));
                    account.Role = role;
                    account.Disabled = disabled;
                    undo = () =>
                    {
                        account.DisplayName = oldName;
                        account.Role = oldRole;
                        account.Disabled = oldDisabled;
                        account.PasswordHash = oldHash;
                        account.PasswordSalt = oldSalt;
                        account.PasswordIterations = oldIterations;
                    };
                    done = "User " + account.Username + " saved" + (newPassword ? ", with a new password." : ".");
                    return null;
                }

                case OpDelete:
                {
                    if (account == null) return "There is no user \"" + username + "\" on that PC.";
                    if (account.IsAdmin && !account.Disabled && db.ActiveAdminCount <= 1)
                        return account.Username + " is the only active administrator on that PC: make another user an Admin first.";
                    int index = db.Accounts.IndexOf(account);
                    db.Accounts.RemoveAt(index);
                    undo = () => db.Accounts.Insert(Math.Min(index, db.Accounts.Count), account);
                    done = "User " + account.Username + " deleted.";
                    return null;
                }

                case OpUserPermissions:
                {
                    if (account == null) return "There is no user \"" + username + "\" on that PC.";
                    if (account.IsAdmin)
                        return account.Username + " is an Admin and can do everything: make them a Member first to give them their own permissions.";
                    bool oldOwn = account.OwnPermissions;
                    List<string> oldList = account.Permissions;
                    List<Permission> chosen = AdminProtocol.Bool(op, "own") ? ReadPermissions(op, "p") : null;
                    UserDatabase.SetOwnPermissions(account, chosen);
                    undo = () =>
                    {
                        account.OwnPermissions = oldOwn;
                        account.Permissions = oldList;
                    };
                    done = chosen == null
                        ? account.Username + " uses the Member Permissions again."
                        : "Permissions of " + account.Username + " saved: " + (chosen.Count == 0
                            ? "nothing but look up students and preview cards."
                            : string.Join(", ", chosen.Select(PermissionInfo.Title)) + ".");
                    return null;
                }

                case OpPermissions:
                {
                    // A permission this Card Studio does not know yet (ADMIN_CARD is newer) is left out.
                    List<Permission> chosen = ReadPermissions(op, "p");
                    List<string> old = db.MemberPermissions;
                    db.SetMemberPermissions(chosen);
                    undo = () => db.MemberPermissions = old;
                    done = "Member permissions saved: " + (chosen.Count == 0
                        ? "nothing but look up students and preview cards."
                        : string.Join(", ", chosen.Select(PermissionInfo.Title)) + ".");
                    return null;
                }
            }
            return "Unknown change \"" + kind + "\".";
        }

        private static string ReadRole(Dictionary<string, object> op, out UserRole role)
        {
            if (Enum.TryParse(AdminProtocol.Str(op, "r") ?? "", true, out role) && Enum.IsDefined(typeof(UserRole), role)) return null;
            return "Unknown role.";
        }

        /// <summary>Copies the hash, salt and iterations of the change into <paramref name="account"/>; false when they are not valid.</summary>
        private static bool ReadPassword(Dictionary<string, object> op, UserAccount account)
        {
            string hash = AdminProtocol.Str(op, "ph"), salt = AdminProtocol.Str(op, "ps");
            long iterations = AdminProtocol.Long(op, "pi") ?? 0;
            if (string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(salt) || iterations < 10000 || iterations > 10000000) return false;
            try
            {
                if (Convert.FromBase64String(hash).Length < 16 || Convert.FromBase64String(salt).Length < 8) return false;
            }
            catch (FormatException)
            {
                return false;
            }
            account.PasswordHash = hash;
            account.PasswordSalt = salt;
            account.PasswordIterations = (int)iterations;
            return true;
        }

        /// <summary>The users (never their password hashes) and what Members may do, as the reply's "data".</summary>
        private static Dictionary<string, object> Snapshot(UserDatabase db, UserAccount signedIn)
        {
            var users = new List<object>();
            int bytes = 0, more = 0;
            JavaScriptSerializer json = Json();
            foreach (UserAccount a in db.Accounts.OrderBy(a => a.Role).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var u = new Dictionary<string, object>
                {
                    { "u", a.Username }, { "n", Clip(a.DisplayName) }, { "r", a.Role.ToString() }, { "d", a.Disabled },
                    { "last", a.LastSignIn == null ? "" : a.LastSignIn.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) }
                };
                if (a.OwnPermissions)
                {
                    u["own"] = true;
                    u["p"] = PermissionInfo.Grantable.Where(p => a.Permissions.Contains(p.ToString(), StringComparer.OrdinalIgnoreCase))
                                                     .Select(p => p.ToString()).ToList();
                }
                bytes += Encoding.UTF8.GetByteCount(json.Serialize(u)) + 1;
                if (bytes > MaxDataBytes) { more++; continue; }
                users.Add(u);
            }
            return new Dictionary<string, object>
            {
                { "me", signedIn == null ? "" : signedIn.Username },
                { "perms", PermissionInfo.Grantable.Where(db.MemberHas).Select(p => p.ToString()).ToList() },
                { "users", users },
                { "more", more }
            };
        }

        private static string Clip(string s)
        {
            s = (s ?? "").Trim();
            return s.Length <= MaxNameLength ? s : s.Substring(0, MaxNameLength);
        }
    }

    /// <summary>What <see cref="UserAdmin.Run"/> did on the PC.</summary>
    public sealed class UserAdminResult
    {
        /// <summary>Why the change could not run, or null.</summary>
        public string Error { get; set; }
        /// <summary>What happened, when <see cref="Error"/> is null.</summary>
        public string Done { get; set; }
        /// <summary>True when the user list was changed and saved.</summary>
        public bool Changed { get; set; }
        /// <summary>The list afterwards (the reply's "data").</summary>
        public Dictionary<string, object> Users { get; set; }
    }

    /// <summary>The users of one PC, as ADMIN_CARD sees them.</summary>
    public sealed class RemoteUsers
    {
        public List<RemoteUser> Accounts = new List<RemoteUser>();
        public List<Permission> MemberPermissions = new List<Permission>();
        /// <summary>User name signed in to Card Studio on the PC now; "" = the Sign In window is open.</summary>
        public string SignedIn = "";
        /// <summary>Users left out of the reply because it was full.</summary>
        public int More;

        public RemoteUser Find(string username)
        {
            return Accounts.FirstOrDefault(a => string.Equals(a.Username, username, StringComparison.OrdinalIgnoreCase));
        }
    }

    public sealed class RemoteUser
    {
        public string Username;
        public string DisplayName;
        public UserRole Role;
        public bool Disabled;
        /// <summary>"yyyy-MM-dd HH:mm", "" = never.</summary>
        public string LastSignIn;
        /// <summary>This user's own permissions; null = the Member Permissions every Member shares.</summary>
        public List<Permission> Permissions;

        public string Name { get { return string.IsNullOrWhiteSpace(DisplayName) ? Username : DisplayName.Trim(); } }
        public bool IsAdmin { get { return Role == UserRole.Admin; } }
    }
}
