using FoodSave.Services;

namespace FoodSave.Models;

/// <summary>Data yang diisi pada form login dan hasil autentikasinya.</summary>
public sealed class LoginRequest
{
    public string Email { get; set; }
    public string Password { get; set; }
    public User? AuthenticatedUser { get; private set; }

    // Constructor tanpa parameter untuk isian yang akan diberikan kemudian.
    public LoginRequest() : this("", "") { }

    // Constructor dengan parameter langsung menerima isian dari form.
    public LoginRequest(string email, string password)
    {
        Email = email;
        Password = password;
    }

    public async Task<bool> LoginAsync(IFoodSaveRepository repository)
    {
        AuthenticatedUser = await repository.LoginAsync(Email, Password);
        return AuthenticatedUser is not null;
    }
}
