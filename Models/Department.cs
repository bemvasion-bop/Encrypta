using System.ComponentModel.DataAnnotations;

namespace SecureFileEncryption.API.Models;

public class Department
{
    public int Id { get; set; }

    [Required]
    public string DepartmentName { get; set; } = string.Empty;

    public ICollection<User> Users { get; set; } = new List<User>();
}
