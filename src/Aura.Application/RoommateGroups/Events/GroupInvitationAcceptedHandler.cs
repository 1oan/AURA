using Aura.Application.Common.Events;
using Aura.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Aura.Application.RoommateGroups.Events;

public class GroupInvitationAcceptedHandler(
    IRoommateGroupRepository groupRepository,
    IRoomAssignmentRepository roomAssignmentRepository,
    ILogger<GroupInvitationAcceptedHandler> logger) : INotificationHandler<GroupInvitationAcceptedEvent>
{
    public async Task Handle(GroupInvitationAcceptedEvent notification, CancellationToken cancellationToken)
    {
        var group = await groupRepository.FindByIdAsync(notification.GroupId, cancellationToken);
        if (group is null)
        {
            logger.LogWarning("Group {GroupId} not found while handling accepted invitation.", notification.GroupId);
            return;
        }

        group.AddMember(notification.InviteeUserId);

        // If the accepting member already has a room, make it the group's anchor so other members
        // get placed there when the group locks.
        if (group.AnchorRoomId is null)
        {
            var existing = await roomAssignmentRepository.FindByUserAndPeriodAsync(
                notification.InviteeUserId, group.AllocationPeriodId, cancellationToken);
            if (existing is not null)
                group.SetAnchor(existing.RoomId);
        }

        await groupRepository.SaveChangesAsync(cancellationToken);
    }
}
