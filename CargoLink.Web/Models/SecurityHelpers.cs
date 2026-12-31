using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;
using CargoLink.Web.Data;

namespace CargoLink.Web.Models
{
    /// <summary>
    /// Five enterprise RBAC roles enforced on the backend across every controller.
    /// Legacy v2 roles (Owner, Dispatcher, User) are auto-normalized seamlessly.
    /// </summary>
    public static class CargoLinkRoles
    {
        public const string Administrator = "Administrator";
        public const string LogisticsManager = "LogisticsManager";
        public const string Dispatcher = "Dispatcher";
        public const string WarehouseOperator = "WarehouseOperator";
        public const string TrackingViewer = "TrackingViewer";

        // Compatibility constants kept for clean readability
        public const string Owner = Administrator;
        public const string User = TrackingViewer;

        public static readonly string[] All = new string[]
        {
            Administrator,
            LogisticsManager,
            Dispatcher,
            WarehouseOperator,
            TrackingViewer
        };

        public const string ManagementRoles = Administrator + "," + LogisticsManager;
        public const string DispatchRoles = Administrator + "," + LogisticsManager + "," + Dispatcher;
        public const string OperationalRoles = Administrator + "," + LogisticsManager + "," + Dispatcher + "," + WarehouseOperator;
        public const string AllRoles = Administrator + "," + LogisticsManager + "," + Dispatcher + "," + WarehouseOperator + "," + TrackingViewer;

        public static bool IsValid(string role)
        {
            if (string.IsNullOrWhiteSpace(role)) return false;
            string r = role.Trim();
            return string.Equals(r, Administrator, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(r, "Owner", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(r, LogisticsManager, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(r, Dispatcher, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(r, WarehouseOperator, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(r, TrackingViewer, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(r, "User", StringComparison.OrdinalIgnoreCase);
        }

        public static string Normalize(string role)
        {
            if (string.IsNullOrWhiteSpace(role)) return TrackingViewer;
            string r = role.Trim();
            if (string.Equals(r, Administrator, StringComparison.OrdinalIgnoreCase) || string.Equals(r, "Owner", StringComparison.OrdinalIgnoreCase)) return Administrator;
            if (string.Equals(r, LogisticsManager, StringComparison.OrdinalIgnoreCase)) return LogisticsManager;
            if (string.Equals(r, Dispatcher, StringComparison.OrdinalIgnoreCase)) return Dispatcher;
            if (string.Equals(r, WarehouseOperator, StringComparison.OrdinalIgnoreCase)) return WarehouseOperator;
            return TrackingViewer;
        }

        public static string GetDisplayLabel(string role)
        {
            switch (Normalize(role))
            {
                case Administrator: return "Administrator";
                case LogisticsManager: return "Logistics Manager";
                case Dispatcher: return "Dispatcher";
                case WarehouseOperator: return "Warehouse Operator";
                default: return "Tracking Viewer";
            }
        }
    }

    public static class PasswordHasher
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int Iterations = 60000;

        public static void HashPassword(string password, out string hashBase64, out string saltBase64)
        {
            byte[] salt = new byte[SaltSize];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(salt);
            }
            byte[] hash;
            using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256))
            {
                hash = pbkdf2.GetBytes(HashSize);
            }
            saltBase64 = Convert.ToBase64String(salt);
            hashBase64 = Convert.ToBase64String(hash);
        }

        public static bool VerifyPassword(string password, string expectedHashBase64, string saltBase64)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(expectedHashBase64) || string.IsNullOrEmpty(saltBase64))
                return false;

            byte[] salt;
            byte[] expectedHash;
            try
            {
                salt = Convert.FromBase64String(saltBase64);
                expectedHash = Convert.FromBase64String(expectedHashBase64);
            }
            catch
            {
                return false;
            }

            byte[] actualHash;
            using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256))
            {
                actualHash = pbkdf2.GetBytes(expectedHash.Length);
            }
            return ConstantTimeEquals(actualHash, expectedHash);
        }

        private static bool ConstantTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= (a[i] ^ b[i]);
            return diff == 0;
        }
    }

    public static class LoginThrottle
    {
        private class AttemptInfo
        {
            public int Count;
            public DateTime LockUntilUtc;
        }

        private static readonly ConcurrentDictionary<string, AttemptInfo> _attempts =
            new ConcurrentDictionary<string, AttemptInfo>(StringComparer.OrdinalIgnoreCase);

        private const int MaxAttempts = 5;
        private const int LockMinutes = 5;

        public static bool IsLockedOut(string key, out int remainingSeconds)
        {
            remainingSeconds = 0;
            if (string.IsNullOrWhiteSpace(key)) return false;
            AttemptInfo info;
            if (_attempts.TryGetValue(key.Trim(), out info) && info.LockUntilUtc > DateTime.UtcNow)
            {
                remainingSeconds = (int)Math.Ceiling((info.LockUntilUtc - DateTime.UtcNow).TotalSeconds);
                return true;
            }
            return false;
        }

        public static void RecordFailure(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            AttemptInfo info = _attempts.GetOrAdd(key.Trim(), _ => new AttemptInfo());
            lock (info)
            {
                if (info.LockUntilUtc > DateTime.MinValue && info.LockUntilUtc <= DateTime.UtcNow)
                {
                    info.Count = 0;
                    info.LockUntilUtc = DateTime.MinValue;
                }
                info.Count++;
                if (info.Count >= MaxAttempts)
                {
                    info.LockUntilUtc = DateTime.UtcNow.AddMinutes(LockMinutes);
                }
            }
        }

        public static void Reset(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            AttemptInfo removed;
            _attempts.TryRemove(key.Trim(), out removed);
        }
    }

    public static class CsvHelper
    {
        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "\"\"";
            string safe = value;
            if (safe.StartsWith("=") || safe.StartsWith("+") || safe.StartsWith("-") || safe.StartsWith("@") || safe.StartsWith("\t") || safe.StartsWith("\r"))
            {
                safe = "'" + safe;
            }
            return "\"" + safe.Replace("\"", "\"\"") + "\"";
        }
    }

    public static class AuthTicketHelper
    {
        public static bool IsCurrentRequestSecure()
        {
            HttpContext ctx = HttpContext.Current;
            if (ctx == null || ctx.Request == null) return false;
            HttpRequest req = ctx.Request;
            if (req.IsSecureConnection) return true;
            string proto = req.Headers["X-Forwarded-Proto"];
            if (string.Equals(proto, "https", StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrEmpty(req.Headers["X-ARR-SSL"])) return true;
            return false;
        }

        public static void IssueAuthCookie(HttpResponseBase response, AppUser user, bool rememberMe)
        {
            int minutes = rememberMe ? 10080 : 1440;
            string role = CargoLinkRoles.Normalize(user.Role);
            string userData = role + "|" + (user.FullName ?? user.Email).Replace("|", " ") + "|" + user.Id;
            FormsAuthenticationTicket ticket = new FormsAuthenticationTicket(
                1,
                user.Email,
                DateTime.Now,
                DateTime.Now.AddMinutes(minutes),
                rememberMe,
                userData,
                FormsAuthentication.FormsCookiePath
            );

            string encrypted = FormsAuthentication.Encrypt(ticket);
            HttpCookie cookie = new HttpCookie(FormsAuthentication.FormsCookieName, encrypted);
            cookie.HttpOnly = true;
            cookie.Path = FormsAuthentication.FormsCookiePath;
            cookie.SameSite = SameSiteMode.Lax;
            if (rememberMe) cookie.Expires = ticket.Expiration;
            if (FormsAuthentication.RequireSSL || IsCurrentRequestSecure()) cookie.Secure = true;
            response.Cookies.Add(cookie);
        }

        public static IPrincipal RestorePrincipal(HttpCookie authCookie)
        {
            if (authCookie == null || string.IsNullOrEmpty(authCookie.Value)) return null;
            try
            {
                FormsAuthenticationTicket ticket = FormsAuthentication.Decrypt(authCookie.Value);
                if (ticket == null || ticket.Expired) return null;

                AppUser liveUser = CargoLinkStore.Current.GetUserByEmail(ticket.Name);
                if (liveUser == null || !liveUser.IsActive) return null;

                string role = CargoLinkRoles.Normalize(liveUser.Role);
                FormsIdentity identity = new FormsIdentity(ticket);
                return new GenericPrincipal(identity, new string[] { role });
            }
            catch
            {
                return null;
            }
        }
    }

    public class CargoLinkAuthorizeAttribute : AuthorizeAttribute
    {
        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            if (filterContext.HttpContext.User != null && filterContext.HttpContext.User.Identity != null && filterContext.HttpContext.User.Identity.IsAuthenticated)
            {
                filterContext.HttpContext.Response.StatusCode = 403;
                filterContext.HttpContext.Response.TrySkipIisCustomErrors = true;
                filterContext.Result = new RedirectResult("~/Account/AccessDenied");
            }
            else
            {
                base.HandleUnauthorizedRequest(filterContext);
            }
        }
    }
}
