using Burrow.Startup.Models.Results;

namespace Burrow.Tests.Unit.Models;

[TestFixture]
public class ResultModelsTests
{
    [Test]
    public void ServiceResult_AsSuccess_SetsSuccessEmptyMessageAndData()
    {
        var result = ServiceResult<int>.AsSuccess(42);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Message, Is.EqualTo(string.Empty));
        Assert.That(result.Data, Is.EqualTo(42));
    }

    [Test]
    public void ServiceResult_AsFailure_SetsFailureMessageAndDefaultData()
    {
        var result = ServiceResult<string>.AsFailure("Something went wrong");

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Message, Is.EqualTo("Something went wrong"));
        Assert.That(result.Data, Is.Null);
    }

    [Test]
    public void TunnelSpawnResult_AsSuccess_SetsIsSuccessTrueAndNullError()
    {
        var result = TunnelSpawnResult.AsSuccess();

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.ErrorMessage, Is.Null);
    }

    [Test]
    public void TunnelSpawnResult_AsFailure_SetsIsSuccessFalseAndErrorMessage()
    {
        var result = TunnelSpawnResult.AsFailure("Port in use");

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.ErrorMessage, Is.EqualTo("Port in use"));
    }
}
