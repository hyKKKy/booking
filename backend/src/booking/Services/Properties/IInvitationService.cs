using booking.Common;
using booking.DTOs.Invitations;

namespace booking.Services.Properties
{
    public interface IInvitationService
    {
        // For the owners of a hotel (and admins).
        Task<Result<IReadOnlyList<InvitationDto>>> GetAsync(Guid hotelId, Actor actor, CancellationToken cancellationToken);

        Task<Result<CreatedInvitationDto>> CreateAsync(
            Guid hotelId, CreateInvitationDto dto, Actor actor, CancellationToken cancellationToken);

        Task<Result> RevokeAsync(Guid hotelId, Guid invitationId, Actor actor, CancellationToken cancellationToken);

        // For the invited person.
        Task<Result<InvitationPreviewDto>> PreviewAsync(string token, Guid userId, CancellationToken cancellationToken);

        Task<Result<AcceptedInvitationDto>> AcceptAsync(string token, Guid userId, CancellationToken cancellationToken);
    }
}
