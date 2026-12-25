using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Hotels;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    public class FavoriteTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        [Fact]
        public async Task SavingIsIdempotent_ListsNewestFirst_AndRemovingIsIdempotent()
        {
            var client = Fixture.CreateClientFor(await Data.AddUserAsync());
            var first = await Data.AddHotelAsync();
            var second = await Data.AddHotelAsync();

            var add1 = await client.PutAsync($"/api/favorites/{first}", null, Ct);
            var add1Again = await client.PutAsync($"/api/favorites/{first}", null, Ct);
            Fixture.Time.Advance(TimeSpan.FromMinutes(1));
            await client.PutAsync($"/api/favorites/{second}", null, Ct);
            var list = await client.GetFromJsonAsync<List<HotelDto>>("/api/favorites", Ct);
            var isSaved = await client.GetAsync($"/api/favorites/{first}", Ct);
            var remove = await client.DeleteAsync($"/api/favorites/{first}", Ct);
            var removeAgain = await client.DeleteAsync($"/api/favorites/{first}", Ct);
            var isSavedAfter = await client.GetAsync($"/api/favorites/{first}", Ct);

            Assert.Equal(HttpStatusCode.NoContent, add1.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, add1Again.StatusCode);
            Assert.Equal([second, first], list!.Select(h => h.Id));
            Assert.Equal(HttpStatusCode.NoContent, isSaved.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, removeAgain.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, isSavedAfter.StatusCode);
        }

        [Fact]
        public async Task OnlyPublicHotelsCanBeSaved_AndASuspendedOneDisappearsFromTheList()
        {
            var client = Fixture.CreateClientFor(await Data.AddUserAsync());
            var hotel = await Data.AddHotelAsync();
            await client.PutAsync($"/api/favorites/{hotel}", null, Ct);
            await Fixture.WithDbAsync(async c =>
            {
                var h = await c.Hotels.SingleAsync(x => x.Id == hotel, Ct);
                h.Status = HotelStatus.Suspended;
                await c.SaveChangesAsync(Ct);
            });

            var missing = await client.PutAsync($"/api/favorites/{Guid.NewGuid()}", null, Ct);
            var suspended = await client.PutAsync($"/api/favorites/{hotel}", null, Ct);
            var list = await client.GetFromJsonAsync<List<HotelDto>>("/api/favorites", Ct);

            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, suspended.StatusCode);
            Assert.Empty(list!);
        }

        [Fact]
        public async Task EachUserSeesOnlyTheirOwn_AndAnonymousIsRefused()
        {
            var a = Fixture.CreateClientFor(await Data.AddUserAsync());
            var b = Fixture.CreateClientFor(await Data.AddUserAsync());
            var hotel = await Data.AddHotelAsync();
            await a.PutAsync($"/api/favorites/{hotel}", null, Ct);

            var listB = await b.GetFromJsonAsync<List<HotelDto>>("/api/favorites", Ct);
            var anonymous = await Fixture.CreateAnonymousClient().GetAsync("/api/favorites", Ct);

            Assert.Empty(listB!);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        }

        [Fact]
        public async Task TheLimitHoldsAlsoInParallel()
        {
            var user = await Data.AddUserAsync();
            var client = Fixture.CreateClientFor(user);
            var hotels = new List<Guid>();
            for (int i = 0; i < 4; i++)
            {
                hotels.Add(await Data.AddHotelAsync());
            }

            await Fixture.WithDbAsync(async c =>
            {
                var filler = new List<Hotel>();
                for (int i = 0; i < booking.Common.FavoriteLimits.PerUserMax - 2; i++)
                {
                    filler.Add(new Hotel { Name = $"Filler {i}", Address = "Main street 1", City = "Lviv" });
                }

                c.Hotels.AddRange(filler);
                await c.SaveChangesAsync(Ct);
                c.Favorites.AddRange(filler.Select(h => new Favorite { UserId = user.Id, HotelId = h.Id, CreatedAt = Fixture.Time.GetUtcNow() }));
                await c.SaveChangesAsync(Ct);
            });

            var results = await RunInParallelAsync(hotels.Select<Guid, Func<Task<HttpStatusCode>>>(
                id => async () => (await client.PutAsync($"/api/favorites/{id}", null, Ct)).StatusCode));

            Assert.Equal(2, results.Count(r => r == HttpStatusCode.NoContent));
            Assert.Equal(2, results.Count(r => r == HttpStatusCode.Conflict));
            Assert.Equal(booking.Common.FavoriteLimits.PerUserMax, await Fixture.WithDbAsync(c => c.Favorites.CountAsync(f => f.UserId == user.Id, Ct)));
        }
    }
}
