using Aura.Application.Common.Interfaces;
using Aura.Domain.Events;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Aura.Application.RoomAssignments.Events;

public class GroupLockedRoomPlacementHandler(
    IRoomAssignmentService roomAssignmentService,
    IRoomRepository roomRepository,
    IUserRepository userRepository,
    IDormitoryRepository dormitoryRepository,
    IEmailService emailService,
    ILogger<GroupLockedRoomPlacementHandler> logger) : INotificationHandler<GroupLockedEvent>
{
    public async Task Handle(GroupLockedEvent notification, CancellationToken cancellationToken)
    {
        var assignments = await roomAssignmentService.PlaceGroupAsync(notification.GroupId, cancellationToken);
        if (assignments.Count == 0)
        {
            logger.LogWarning("No assignments created for group {GroupId}", notification.GroupId);
            return;
        }

        var dorm = await dormitoryRepository.FindByIdAsync(notification.DormitoryId, cancellationToken);
        if (dorm is null)
        {
            logger.LogWarning("Skipped placement emails for group {GroupId} — dormitory missing.", notification.GroupId);
            return;
        }

        // A group that didn't fit in one room is split across several; email each room's occupants
        // with the roommates they actually ended up next to.
        foreach (var perRoom in assignments.GroupBy(a => a.RoomId))
        {
            var room = await roomRepository.FindByIdAsync(perRoom.Key, cancellationToken);
            var users = await userRepository.GetByIdsAsync(perRoom.Select(a => a.UserId).ToList(), cancellationToken);
            if (room is null || users.Count == 0)
            {
                logger.LogWarning("Skipped placement emails for room {RoomId} of group {GroupId} — missing data.", perRoom.Key, notification.GroupId);
                continue;
            }

            var roommateFirstNames = users.Select(u => u.FirstName).ToArray();
            foreach (var user in users)
            {
                if (string.IsNullOrWhiteSpace(user.Email)) continue;
                await emailService.SendPlacementConfirmationAsync(
                    user.Email, user.FirstName, dorm.Name, room.Number, roommateFirstNames, cancellationToken);
            }
        }
    }
}
