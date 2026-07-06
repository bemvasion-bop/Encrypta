using System.ComponentModel.DataAnnotations;

namespace SecureFileEncryption.API.Models;

public class Role
{
    public int Id { get; set; }

    [Required]
    public string RoleName { get; set; } = string.Empty;

    public ICollection<User> Users { get; set; } = new List<User>();
}
