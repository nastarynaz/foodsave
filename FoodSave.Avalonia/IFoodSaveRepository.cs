using FoodSave.Models;

namespace FoodSave.Services;

public interface IFoodSaveRepository
{
    Task InitializeAsync();
    Task<User> RegisterAsync(string name, string email, string password);
    Task<User?> LoginAsync(string email, string password);
    Task<List<FoodItem>> GetFoodsAsync(int userId);
    Task SaveFoodAsync(int userId, FoodItem item);
}
