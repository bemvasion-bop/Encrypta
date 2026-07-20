namespace SecureFileEncryption.API.Models;

public class DepartmentSharingPolicy
{
    public int Id { get; set; }

    public int SourceDepartmentId { get; set; }

    public int TargetDepartmentId { get; set; }

    public Department SourceDepartment { get; set; } = null!;

    public Department TargetDepartment { get; set; } = null!;
}
