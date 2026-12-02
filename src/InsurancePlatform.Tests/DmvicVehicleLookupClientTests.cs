using System.Text.Json.Nodes;
using InsurancePlatform.Application.Integrations;
using InsurancePlatform.Domain.Common;
using InsurancePlatform.Infrastructure.Integrations.Scapi;

namespace InsurancePlatform.Tests;

/// <summary>
/// Locks in the Bima-compatible D-MVIC vehicle_search request/response shape:
/// interface DMVICINTERMEDIARY, body { VehicleRegistrationNumber }, and
/// output.callbackObj.Vehicle with the fields the portal/website autofill uses.
/// </summary>
public class DmvicVehicleLookupClientTests
{
    [Fact]
    public async Task ValidPlate_UsesBimaRequestShapeAndReturnsVehicle()
    {
        var gateway = new FakeGateway { Response = BuildResponse(success: true) };
        var client = new DmvicVehicleLookupClient(gateway, new SilentLogger());

        var result = await client.LookupAsync("kda 123a");

        Assert.Equal(1, gateway.Calls);
        Assert.Equal("DMVICINTERMEDIARY", gateway.Route!.Interface);
        Assert.Equal("vehicle_search", gateway.Route.RequestType);
        Assert.False(string.IsNullOrWhiteSpace(gateway.Route.ExternalRefNumber));
        Assert.Equal("KDA123A", gateway.Body!["VehicleRegistrationNumber"]?.ToString());

        Assert.NotNull(result);
        Assert.Equal("KDA123A", result.RegistrationNumber);
        Assert.Equal("CHS123", result.ChassisNumber);
        Assert.Equal("ENG456", result.EngineNumber);
        Assert.Equal("Toyota", result.Make);
        Assert.Equal("Vitz", result.Model);
        Assert.Equal(2018, result.YearOfManufacture);
        Assert.Equal("Hatchback", result.BodyType);
        Assert.Equal("White", result.Color);
        Assert.Equal("1500", result.CubicCapacity);
    }

    [Fact]
    public async Task WrappedGatewayResponse_IsAlsoParsed()
    {
        var gateway = new FakeGateway { Response = BuildResponse(success: true, wrapped: true) };
        var client = new DmvicVehicleLookupClient(gateway, new SilentLogger());

        var result = await client.LookupAsync("KDA123A");

        Assert.NotNull(result);
        Assert.Equal("Toyota", result.Make);
    }

    [Fact]
    public async Task UnsuccessfulLookup_ReturnsNull()
    {
        var gateway = new FakeGateway { Response = BuildResponse(success: false) };
        var client = new DmvicVehicleLookupClient(gateway, new SilentLogger());

        Assert.Null(await client.LookupAsync("KDA123A"));
    }

    [Fact]
    public async Task MissingVehicle_ReturnsNull()
    {
        var gateway = new FakeGateway
        {
            Response = new JsonObject { ["output"] = new JsonObject { ["success"] = true } }
        };
        var client = new DmvicVehicleLookupClient(gateway, new SilentLogger());

        Assert.Null(await client.LookupAsync("KDA123A"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AB")]
    public async Task BlankOrTooShortPlate_DoesNotCallGateway(string? plate)
    {
        var gateway = new FakeGateway();
        var client = new DmvicVehicleLookupClient(gateway, new SilentLogger());

        Assert.Null(await client.LookupAsync(plate!));
        Assert.Equal(0, gateway.Calls);
    }

    private static JsonObject BuildResponse(bool success, bool wrapped = false)
    {
        var vehicle = new JsonObject
        {
            ["VehicleRegistrationNumber"] = "KDA123A",
            ["ChassisNumber"] = "CHS123",
            ["EngineNumber"] = "ENG456",
            ["VehicleMake"] = "Toyota",
            ["VehicleModel"] = "Vitz",
            ["VehicleRegistrationYear"] = "2018",
            ["BodyType"] = "Hatchback",
            ["color"] = "White",
            ["passengerCapacity"] = "5",
            ["cubicCapacity"] = "1500"
        };

        var output = new JsonObject
        {
            ["success"] = success,
            ["callbackObj"] = new JsonObject { ["Vehicle"] = vehicle }
        };

        return wrapped
            ? new JsonObject { ["error_desc"] = new JsonObject { ["output"] = output } }
            : new JsonObject { ["output"] = output };
    }

    private sealed class FakeGateway : IScapiGatewayClient
    {
        public JsonObject? Response { get; set; }
        public ScapiMessageRoute? Route { get; private set; }
        public JsonObject? Body { get; private set; }
        public int Calls { get; private set; }

        public Task<JsonObject?> InvokeAsync(ScapiMessageRoute route, JsonObject messageBody)
        {
            Calls++;
            Route = route;
            Body = messageBody;
            return Task.FromResult(Response);
        }
    }

    private sealed class SilentLogger : ILoggerManager
    {
        public void LogInfo(string message) { }
        public void LogWarn(string message) { }
        public void LogDebug(string message) { }
        public void LogError(string message) { }
        public void LogError(string message, Exception exception) { }
    }
}
