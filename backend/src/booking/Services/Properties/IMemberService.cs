using booking.Common;
using booking.DTOs.Members;

namespace booking.Services.Properties
{
    // Who works on a hotel. Only its owners (and admins) may see or change this.
    public interface IMemberService
    {
        Task<Result<IReadOnlyList<MemberDto>>> GetAsync(Guid hotelId, Actor actor, CancellationToken cancellationToken);

        Task<Result<MemberDto>> AddAsync(Guid hotelId, AddMemberDto dto, Actor actor, CancellationToken cancellationToken);

        Task<Result> RemoveAsync(Guid hotelId, Guid userId, Actor actor, CancellationToken cancellationToken);
    }
}
