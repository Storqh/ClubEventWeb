using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ClubEventWeb.Models;

public partial class Attendee
{
    public int Id { get; set; }

    public int EventId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100)]
    public string FullName { get; set; } = null!;

    [Required(ErrorMessage = "Vui lòng nhập mã sinh viên.")]
    [StringLength(20)]
    public string StudentId { get; set; } = null!;

    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [StringLength(256)]
    public string Email { get; set; } = null!;

    public DateTime RegistrationDate { get; set; }

    public bool IsCheckedIn { get; set; }

    public DateTime? CheckInTime { get; set; }

    public bool IsWaitlisted { get; set; }

    public bool IsCancelled { get; set; }

    [StringLength(32)]
    public string? CheckInToken { get; set; }

    public virtual Event? Event { get; set; }
}