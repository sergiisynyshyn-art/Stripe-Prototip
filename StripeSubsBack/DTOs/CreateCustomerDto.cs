namespace StripeSubsDemo.DTOs;

using System.ComponentModel.DataAnnotations;

public class CreateCustomerDto
{
    [Range(1, int.MaxValue)]
    public int UserId { get; set; }

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;
}