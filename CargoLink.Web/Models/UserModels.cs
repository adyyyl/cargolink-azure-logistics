using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CargoLink.Web.Models
{
    public class AppUser
    {
        public AppUser()
        {
            SavedContainers = new List<string>();
        }

        public string Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Company { get; set; }
        public string Phone { get; set; }
        public string Role { get; set; }
        public string PasswordHash { get; set; }
        public string PasswordSalt { get; set; }
        public bool IsActive { get; set; }
        public bool MustChangePassword { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? LastLoginUtc { get; set; }
        public List<string> SavedContainers { get; set; }
    }

    public class AuditEntry
    {
        public string Id { get; set; }
        public DateTime TimestampUtc { get; set; }
        public string ActorEmail { get; set; }
        public string ActorRole { get; set; }
        public string Action { get; set; }
        public string Target { get; set; }
        public string Details { get; set; }
        public string Severity { get; set; } // Info, Success, Warning, Security
    }

    public class ShipmentInquiry
    {
        public string Id { get; set; }
        public string UserEmail { get; set; }
        public string UserName { get; set; }
        public string ContainerId { get; set; }
        public string Category { get; set; } // Delay Inquiry, Pickup Request, Damage Claim, Customs Help, General
        public string Subject { get; set; }
        public string Message { get; set; }
        public string Status { get; set; } // Open, In Review, Resolved
        public string ResponseNote { get; set; }
        public string RespondedBy { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public class LoginViewModel
    {
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        public bool RememberMe { get; set; }
        public string ReturnUrl { get; set; }
    }

    public class RegisterViewModel
    {
        [Required(ErrorMessage = "Full name is required.")]
        [StringLength(80, MinimumLength = 2)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; }

        [Display(Name = "Company / Organization")]
        [StringLength(80)]
        public string Company { get; set; }

        [Display(Name = "Phone")]
        [StringLength(24)]
        public string Phone { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [Required(ErrorMessage = "Please confirm your password.")]
        [System.ComponentModel.DataAnnotations.Compare("Password", ErrorMessage = "Passwords do not match.")]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm Password")]
        public string ConfirmPassword { get; set; }
    }

    public class ProfileViewModel
    {
        public string Email { get; set; }
        public string Role { get; set; }
        public bool MustChangePassword { get; set; }

        [Required]
        [StringLength(80, MinimumLength = 2)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; }

        [StringLength(80)]
        public string Company { get; set; }

        [StringLength(24)]
        public string Phone { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Current Password")]
        public string CurrentPassword { get; set; }

        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "New password must be at least 8 characters.")]
        [Display(Name = "New Password")]
        public string NewPassword { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Confirm New Password")]
        public string ConfirmNewPassword { get; set; }
    }

    public class UserPortalViewModel
    {
        public AppUser CurrentUser { get; set; }
        public List<Shipment> WatchlistShipments { get; set; }
        public List<Shipment> MyShipments { get; set; }
        public List<Shipment> Alerts { get; set; }
        public List<ShipmentInquiry> MyInquiries { get; set; }
        public ShipmentSummaryStats NetworkStats { get; set; }
    }

    public class OwnerDashboardViewModel
    {
        public AppUser CurrentOwner { get; set; }
        public ShipmentSummaryStats Stats { get; set; }
        public List<AppUser> Users { get; set; }
        public List<WarehouseStat> WarehouseStats { get; set; }
        public List<ShipmentInquiry> Inquiries { get; set; }
        public List<AuditEntry> AuditLogs { get; set; }
        public int OpenInquiryCount { get; set; }
        public int ActiveUserCount { get; set; }
        public int ActiveWarehouseCount { get; set; }
        public bool DefaultPasswordActive { get; set; }
        public string ActiveTab { get; set; }
    }
}
