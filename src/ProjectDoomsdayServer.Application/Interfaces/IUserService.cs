using ProjectDoomsdayServer.Domain.DbModels;

namespace ProjectDoomsdayServer.Application.Interfaces;

public interface IUserService
{
    User GetUser(string id);

    // wip, ignore for now

    void DeleteUser(string id);
    void CreateUser();
    void UpdateUser();
}
