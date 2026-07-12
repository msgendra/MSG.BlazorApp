using System.ComponentModel.DataAnnotations;

namespace MSG.BlazorApp.Contracts.Parameters;

public class SendTestEmailRequest
{
    [Display(Name = "Parameters.TestEmailRecipient")]
    public string To { get; set; } = string.Empty;
}
