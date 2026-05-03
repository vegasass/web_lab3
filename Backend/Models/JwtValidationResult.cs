namespace Backend.Models
{
    public class JwtValidationResult
    {
        public bool IsValid { get; set; }
        public string Error { get; set; } = "";
        public Dictionary<string, object> Claims { get; set; } = new();

        public static JwtValidationResult Success(Dictionary<string, object> claims)
        {
            return new JwtValidationResult
            {
                IsValid = true,
                Claims = claims
            };
        }

        public static JwtValidationResult Fail(string error)
        {
            return new JwtValidationResult
            {
                IsValid = false,
                Error = error
            };
        }
    }
}
