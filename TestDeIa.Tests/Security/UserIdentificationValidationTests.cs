using System.ComponentModel.DataAnnotations;
using TestDeIa.Application.Common;
using TestDeIa.Shared.Requests.Security;
using Xunit;

namespace TestDeIa.Tests.Security;

public sealed class UserIdentificationValidationTests
{
    [Theory]
    [InlineData("05", "ADMIN", false)]
    [InlineData("05", "1710034065", true)]
    [InlineData("04", "1710034065001", true)]
    [InlineData("06", "AB12345", true)]
    [InlineData("04", "1710034065", false)]
    public void Form_ValidatesIdentificationFormat(string type, string number, bool valid)
    {
        var request = new SecurityUserAdminRequest { TipoIdentificacion = type, Identificacion = number };
        Assert.Equal(valid, !request.Validate(new ValidationContext(request)).Any());
    }

    [Fact]
    public void Backend_RejectsInternalIdentifierAsCedula()
    {
        Assert.Throws<InvalidOperationException>(() => EcuadorIdentificationValidator.EnsureValid("05", "ADMIN", "el usuario"));
    }
}
