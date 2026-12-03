#nullable disable

using System.ComponentModel.DataAnnotations;

namespace VocaDb.Web.Models.User;

public class ResetPassword
{
	[Required]
	public Guid RequestId { get; set; }

	[Required]
	[DataType(DataType.Password)]
	[StringLength(100, MinimumLength = 5)]
	public string NewPass { get; set; }
}
