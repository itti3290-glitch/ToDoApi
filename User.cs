namespace TodoApi;

public partial class User
{
    public int Id { get; set; }

    public string Username { get; set; } = null!;

    /// <summary>Hashed password (never the plain text).</summary>
    public string Password { get; set; } = null!;
}
