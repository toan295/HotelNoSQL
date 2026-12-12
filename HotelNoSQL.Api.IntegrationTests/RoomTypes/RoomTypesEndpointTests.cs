using System.Net;
using System.Net.Http.Json;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.DTOs.RoomTypes;

namespace HotelNoSQL.Api.IntegrationTests.RoomTypes;

[Collection(IntegrationTestCollection.Name)]
public class RoomTypesEndpointTests
{
    private readonly HttpClient _client;

    public RoomTypesEndpointTests(IntegrationTestFixture fixture)
    {
        _client = fixture.Client;
    }

    [Fact]
    public async Task GetAll_Anonymous_Tra200VaCoDuLieuMauTuDataSeeder()
    {
        var response = await _client.GetAsync("/api/v1/room-types");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<RoomTypeDto>>>();
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.NotEmpty(body.Data!);
    }
}
