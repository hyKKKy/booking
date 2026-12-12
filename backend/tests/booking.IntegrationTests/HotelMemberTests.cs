using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Members;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    public class HotelMemberTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private async Task<(Guid Hotel, User Owner, HttpClient Client)> OwnedHotelAsync()
        {
            var owner = await Data.AddUserAsync();
            var hotel = await Data.AddHotelAsync();
            await Data.AddMemberAsync(hotel, owner);
            return (hotel, owner, Fixture.CreateClientFor(owner));
        }

        private static Task<HttpResponseMessage> AddAsync(HttpClient client, Guid hotel, string email, object role) =>
            client.PostAsJsonAsync($"/api/hotels/{hotel}/members", new { email, role }, Ct);

        private Task<int> CountOwnersAsync(Guid hotel) =>
            Fixture.WithDbAsync(context =>
                context.HotelMembers.CountAsync(m => m.HotelId == hotel && m.Role == MemberRole.Owner, Ct));

        [Fact]
        public async Task Owner_AddsListsAndRemovesAManager()
        {
            var (hotel, _, client) = await OwnedHotelAsync();
            var user = await Data.AddUserAsync();

            var added = await AddAsync(client, hotel, user.Email!.ToUpperInvariant(), "Manager");
            var again = await AddAsync(client, hotel, user.Email, "Owner");
            var list = await client.GetFromJsonAsync<List<MemberDto>>($"/api/hotels/{hotel}/members", Ct);
            var removed = await client.DeleteAsync($"/api/hotels/{hotel}/members/{user.Id}", Ct);
            var removedAgain = await client.DeleteAsync($"/api/hotels/{hotel}/members/{user.Id}", Ct);

            Assert.Equal(HttpStatusCode.Created, added.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
            Assert.Equal(2, list!.Count);
            Assert.Contains(list, m => m.UserId == user.Id && m.Role == MemberRole.Manager);
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, removedAgain.StatusCode);
        }

        [Fact]
        public async Task ManagerIsRefusedAndStrangerSeesNothing()
        {
            var (hotel, owner, _) = await OwnedHotelAsync();
            var manager = await Data.AddUserAsync();
            await Data.AddMemberAsync(hotel, manager, MemberRole.Manager);
            var asManager = Fixture.CreateClientFor(manager);
            var asStranger = Fixture.CreateClientFor(await Data.AddUserAsync());
            var path = $"/api/hotels/{hotel}/members";

            Assert.Equal(HttpStatusCode.Forbidden, (await asManager.GetAsync(path, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await AddAsync(asManager, hotel, manager.Email!, "Owner")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await asManager.DeleteAsync($"{path}/{owner.Id}", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await asStranger.GetAsync(path, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await asStranger.DeleteAsync($"{path}/{owner.Id}", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Fixture.CreateAnonymousClient().GetAsync(path, Ct)).StatusCode);
            Assert.Equal(1, await CountOwnersAsync(hotel));
        }

        [Theory]
        [InlineData("Guest")]
        [InlineData(7)]
        public async Task AddMember_UnknownRole_ReturnsBadRequest(object role)
        {
            var (hotel, _, client) = await OwnedHotelAsync();
            var user = await Data.AddUserAsync();

            var response = await AddAsync(client, hotel, user.Email!, role);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task LastOwner_CannotBeRemoved()
        {
            var (hotel, owner, client) = await OwnedHotelAsync();

            var response = await client.DeleteAsync($"/api/hotels/{hotel}/members/{owner.Id}", Ct);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        [Fact]
        public async Task TwoOwners_RemovingEachOtherAtOnce_OneOwnerStays()
        {
            for (var round = 0; round < 5; round++)
            {
                var (hotel, first, asFirst) = await OwnedHotelAsync();
                var second = await Data.AddUserAsync();
                await Data.AddMemberAsync(hotel, second);
                var asSecond = Fixture.CreateClientFor(second);

                var results = await RunInParallelAsync<HttpStatusCode>(
                [
                    async () => (await asFirst.DeleteAsync($"/api/hotels/{hotel}/members/{second.Id}", Ct)).StatusCode,
                    async () => (await asSecond.DeleteAsync($"/api/hotels/{hotel}/members/{first.Id}", Ct)).StatusCode
                ]);

                // The loser is no longer a member by the time its turn comes.
                Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NotFound], results.OrderBy(code => code));
                Assert.Equal(1, await CountOwnersAsync(hotel));
            }
        }
    }
}
