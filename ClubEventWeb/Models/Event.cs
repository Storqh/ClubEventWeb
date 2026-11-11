using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ClubEventWeb.Models;

public partial class Event
{
    public int Id { get; set; }

    [Display(Name = "Tên Sự Kiện")]
    [Required(ErrorMessage = "Vui lòng nhập tên sự kiện.")]
    public string Title { get; set; } = null!;

    [Display(Name = "Mô Tả Chi Tiết")]
    public string? Description { get; set; }

    [Display(Name = "Thời Gian Tổ Chức")]
    [DataType(DataType.DateTime)]
    public DateTime EventDate { get; set; }

    [Display(Name = "Địa Điểm")]
    [Required(ErrorMessage = "Vui lòng nhập địa điểm tổ chức.")]
    public string Location { get; set; } = null!;

    [Display(Name = "Sĩ Số Tối Đa")]
    [Range(0, int.MaxValue, ErrorMessage = "Sĩ số tối thiểu phải từ 0 trở lên.")]
    public int MaxCapacity { get; set; }

    [Display(Name = "Đang Mở Đăng Ký")]
    public bool IsActive { get; set; }

    public virtual ICollection<Attendee> Attendees { get; set; } = new List<Attendee>();
}