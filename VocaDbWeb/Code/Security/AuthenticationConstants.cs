namespace VocaDb.Web.Code.Security;

public static class AuthenticationConstants
{
	public const string WebApiCorsPolicy = nameof(WebApiCorsPolicy);

	/// <summary>
	/// CORS policy for APIs that require authentication. Origins are restricted.
	/// </summary>
	public const string AuthenticatedCorsApiPolicy = nameof(AuthenticatedCorsApiPolicy);
}
