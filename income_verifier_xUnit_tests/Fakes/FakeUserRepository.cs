using income_verifier.Models;
using income_verifier.Repositories.Interfaces;

namespace income_verifier_xUnit_tests.Fakes;

public class FakeUserRepository : IUserRepository
{
    private readonly List<User> _users = [];

    public Task<User?> GetByUsernameAsync(string username)
        => Task.FromResult(_users.FirstOrDefault(u => u.Username == username));

    public Task AddAsync(User user)
    {
        if (user.Id == 0)
            user.Id = _users.Count == 0 ? 1 : _users.Max(u => u.Id) + 1;
        _users.Add(user);
        return Task.CompletedTask;
    }
}
