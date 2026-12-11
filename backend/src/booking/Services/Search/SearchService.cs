using booking.Common;
using booking.Data;
using booking.Domain;
using booking.DTOs.Search;
using booking.Entities;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Search
{
    public class SearchService : ISearchService
    {
        // Until lists are paginated, the cheapest results are returned and the rest is cut off.
        public const int MaxResults = 100;
        private const int MinCityLength = 2;

        private readonly AppDbContext _context;
        private readonly TimeProvider _timeProvider;

        public SearchService(AppDbContext context, TimeProvider timeProvider)
        {
            _context = context;
            _timeProvider = timeProvider;
        }

        public async Task<Result<IReadOnlyList<RoomTypeSearchResultDto>>> SearchRoomTypesAsync(
            SearchRoomTypesQuery query,
            CancellationToken cancellationToken)
        {
            var stay = StayRules.Validate(query.CheckIn, query.CheckOut, StayRules.Today(_timeProvider));
            if (!stay.IsSuccess)
            {
                return Result<IReadOnlyList<RoomTypeSearchResultDto>>.Failure(stay.Error!.Type, stay.Error.Message);
            }

            // Query-string values are not trimmed by the JSON converter, so this is done here.
            var city = query.City.Trim();
            if (city.Length < MinCityLength)
            {
                return Result<IReadOnlyList<RoomTypeSearchResultDto>>.Failure(
                    ErrorType.Validation, $"City must be at least {MinCityLength} characters.");
            }

            // Invariant on this side, so the match does not depend on the server's culture.
            var cityLower = city.ToLowerInvariant();

            // Three queries for any number of results: the candidates, their bookings, their prices.
            var candidates = await _context.RoomTypes
                .Where(rt => rt.Hotel.City.ToLower() == cityLower && rt.Capacity >= query.Guests && rt.Rooms.Any())
                .Select(rt => new Candidate(
                    rt.Id,
                    rt.Name,
                    rt.Capacity,
                    rt.Description,
                    rt.BasePrice,
                    rt.Rooms.Count,
                    rt.HotelId,
                    rt.Hotel.Name,
                    rt.Hotel.City,
                    rt.Hotel.Address))
                .ToListAsync(cancellationToken);

            var ids = candidates.Select(c => c.Id).ToList();

            var staysByType = (await _context.Bookings
                    .Where(b => ids.Contains(b.RoomTypeId)
                        && Booking.ActiveStatuses.Contains(b.Status)
                        && b.CheckIn < query.CheckOut && b.CheckOut > query.CheckIn)
                    .Select(b => new { b.RoomTypeId, b.CheckIn, b.CheckOut })
                    .ToListAsync(cancellationToken))
                .GroupBy(b => b.RoomTypeId)
                .ToDictionary(g => g.Key, g => g.Select(b => new Stay(b.CheckIn, b.CheckOut)).ToList());

            var overridesByType = (await _context.PriceOverrides
                    .Where(po => ids.Contains(po.RoomTypeId) && po.Date >= query.CheckIn && po.Date < query.CheckOut)
                    .Select(po => new { po.RoomTypeId, po.Date, po.Price })
                    .ToListAsync(cancellationToken))
                .GroupBy(po => po.RoomTypeId)
                .ToDictionary(g => g.Key, g => g.ToDictionary(po => po.Date, po => po.Price));

            var results = new List<RoomTypeSearchResultDto>();
            foreach (var candidate in candidates)
            {
                var stays = staysByType.GetValueOrDefault(candidate.Id) ?? [];
                int available = AvailabilityCalculator.AvailableRooms(candidate.RoomCount, stays, query.CheckIn, query.CheckOut);
                if (available == 0)
                {
                    continue;
                }

                IReadOnlyDictionary<DateOnly, decimal> overrides =
                    overridesByType.GetValueOrDefault(candidate.Id) ?? new Dictionary<DateOnly, decimal>();
                var nights = PriceCalculator.Nightly(candidate.BasePrice, overrides, query.CheckIn, query.CheckOut);

                results.Add(new RoomTypeSearchResultDto
                {
                    RoomTypeId = candidate.Id,
                    RoomTypeName = candidate.Name,
                    Capacity = candidate.Capacity,
                    Description = candidate.Description,
                    HotelId = candidate.HotelId,
                    HotelName = candidate.HotelName,
                    City = candidate.City,
                    Address = candidate.Address,
                    AvailableRooms = available,
                    TotalPrice = nights.Sum(n => n.Price),
                    Nights = nights.Select(n => new NightPriceDto { Date = n.Date, Price = n.Price }).ToList()
                });
            }

            IReadOnlyList<RoomTypeSearchResultDto> ordered = results
                .OrderBy(r => r.TotalPrice)
                .ThenBy(r => r.HotelName)
                .ThenBy(r => r.RoomTypeName)
                .ThenBy(r => r.RoomTypeId)
                .Take(MaxResults)
                .ToList();
            return Result<IReadOnlyList<RoomTypeSearchResultDto>>.Success(ordered);
        }

        private sealed record Candidate(
            Guid Id,
            string Name,
            int Capacity,
            string? Description,
            decimal BasePrice,
            int RoomCount,
            Guid HotelId,
            string HotelName,
            string City,
            string Address);
    }
}
