namespace IsshinAsshina.Infrastructure.Security;

public interface IPassengerDataProtector
{
    string Protect(string value);

    string Unprotect(string value);
}
