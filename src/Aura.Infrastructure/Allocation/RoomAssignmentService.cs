using Aura.Application.Common.Interfaces;
using Aura.Domain.Entities;
using Aura.Domain.Enums;
using Aura.Domain.Exceptions;

namespace Aura.Infrastructure.Allocation;

public class RoomAssignmentService(
    IRoomRepository roomRepository,
    IDormAllocationRepository dormAllocationRepository,
    IRoomAssignmentRepository roomAssignmentRepository,
    IUserRepository userRepository,
    IRoommateGroupRepository roommateGroupRepository) : IRoomAssignmentService
{
    public async Task<RoomAssignment> PlaceSoloAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userRepository.FindByIdAsync(userId, cancellationToken)
            ?? throw new DomainException("User not found.");

        var allocation = await dormAllocationRepository.FindActiveByUserAsync(userId, cancellationToken);
        if (allocation is null || allocation.Status != AllocationStatus.Accepted)
            throw new DomainException("No Accepted allocation found for this user in an active period.");

        var existing = await roomAssignmentRepository.FindByUserAndPeriodAsync(userId, allocation.AllocationPeriodId, cancellationToken);
        if (existing is not null)
            throw new DomainException("User is already placed in a room for this period.");

        var gender = user.Gender
            ?? throw new DomainException("Your profile has no gender set; placement requires it.");
        var rooms = await roomRepository.ListByDormitoryAndGenderAsync(allocation.DormitoryId, gender, cancellationToken);
        if (rooms.Count == 0)
            throw new DomainException("No rooms available — contact your dorm admin.");

        var occupancy = await roomAssignmentRepository.GetOccupancyForDormitoryAsync(allocation.DormitoryId, allocation.AllocationPeriodId, cancellationToken);

        var candidate = rooms
            .Select(r => new { Room = r, Occupied = occupancy.TryGetValue(r.Id, out var c) ? c : 0 })
            .Where(x => x.Occupied < x.Room.Capacity)
            .OrderByDescending(x => x.Occupied)
            .ThenBy(x => x.Room.Number)
            .FirstOrDefault();

        if (candidate is null)
            throw new DomainException("No rooms available — contact your dorm admin.");

        var assignment = RoomAssignment.Create(userId, candidate.Room.Id, allocation.AllocationPeriodId);
        await roomAssignmentRepository.AddAsync(assignment, cancellationToken);
        await roomAssignmentRepository.SaveChangesAsync(cancellationToken);

        return assignment;
    }

    public async Task<List<RoomAssignment>> PlaceGroupAsync(Guid groupId, CancellationToken cancellationToken)
    {
        var group = await roommateGroupRepository.FindByIdAsync(groupId, cancellationToken)
            ?? throw new DomainException("Group not found.");

        if (group.Status != GroupStatus.Locked)
            throw new DomainException($"Cannot place group in status {group.Status}.");

        var leader = await userRepository.FindByIdAsync(group.LeaderUserId, cancellationToken)
            ?? throw new DomainException("Leader user not found.");
        var gender = leader.Gender
            ?? throw new DomainException("Group leader has no gender set; placement requires it.");

        var memberIds = group.Members.Select(m => m.UserId).ToList();
        var memberCount = memberIds.Count;

        var rooms = await roomRepository.ListByDormitoryAndGenderAsync(group.DormitoryId, gender, cancellationToken);
        var occupancy = await roomAssignmentRepository.GetOccupancyForDormitoryAsync(group.DormitoryId, group.AllocationPeriodId, cancellationToken);

        // Where each member currently sits, if they placed solo before the group locked.
        var memberAssignments = new Dictionary<Guid, RoomAssignment>();
        foreach (var memberId in memberIds)
        {
            var current = await roomAssignmentRepository.FindByUserAndPeriodAsync(memberId, group.AllocationPeriodId, cancellationToken);
            if (current is not null)
                memberAssignments[memberId] = current;
        }
        var groupMembersInRoom = memberAssignments.Values
            .GroupBy(a => a.RoomId)
            .ToDictionary(g => g.Key, g => g.Count());

        int OccupantsIn(Guid roomId) => occupancy.TryGetValue(roomId, out var n) ? n : 0;
        int GroupMembersIn(Guid roomId) => groupMembersInRoom.TryGetValue(roomId, out var n) ? n : 0;
        // A member already sitting in a room doesn't block it (they can stay), so the group fits when
        // capacity minus the non-group occupants is at least the group size.
        int FreeForGroup(Room room) => room.Capacity - (OccupantsIn(room.Id) - GroupMembersIn(room.Id));

        var created = new List<RoomAssignment>();

        // Phase 1 — keep the whole group together. Prefer the room that already holds the most members
        // (fewest moves), then the tightest fit, then the lowest room number.
        var together = rooms
            .Where(r => FreeForGroup(r) >= memberCount)
            .OrderByDescending(r => GroupMembersIn(r.Id))
            .ThenBy(r => FreeForGroup(r))
            .ThenBy(r => r.Number)
            .FirstOrDefault();

        if (together is not null)
        {
            var moved = memberAssignments.Values.Where(a => a.RoomId != together.Id).ToList();
            foreach (var assignment in moved)
                roomAssignmentRepository.Remove(assignment);
            // Free the unique (user, period) slots before re-inserting the moved members in the target.
            if (moved.Count > 0)
                await roomAssignmentRepository.SaveChangesAsync(cancellationToken);

            foreach (var memberId in memberIds)
            {
                if (memberAssignments.TryGetValue(memberId, out var existing) && existing.RoomId == together.Id)
                    continue;
                var assignment = RoomAssignment.Create(memberId, together.Id, group.AllocationPeriodId, group.Id);
                await roomAssignmentRepository.AddAsync(assignment, cancellationToken);
                created.Add(assignment);
            }

            await roomAssignmentRepository.SaveChangesAsync(cancellationToken);
            return created;
        }

        // Phase 2 — the group can't fit in one room. Leave already-placed members where they are and
        // pack the rest into the rooms with the most free space first. With unit-size occupants this is
        // optimal: it uses the fewest rooms and keeps the largest possible block of the group together.
        var unplaced = memberIds.Where(id => !memberAssignments.ContainsKey(id)).ToList();
        var byFreeDescending = rooms
            .Select(r => new { Room = r, Free = r.Capacity - OccupantsIn(r.Id) })
            .Where(x => x.Free > 0)
            .OrderByDescending(x => x.Free)
            .ThenBy(x => x.Room.Number)
            .ToList();

        var next = 0;
        foreach (var slot in byFreeDescending)
        {
            if (next >= unplaced.Count) break;
            var take = Math.Min(slot.Free, unplaced.Count - next);
            for (var i = 0; i < take; i++)
            {
                var assignment = RoomAssignment.Create(unplaced[next], slot.Room.Id, group.AllocationPeriodId, group.Id);
                await roomAssignmentRepository.AddAsync(assignment, cancellationToken);
                created.Add(assignment);
                next++;
            }
        }

        await roomAssignmentRepository.SaveChangesAsync(cancellationToken);
        return created;
    }

    public async Task<List<Guid>> ForfeitNonCommittedAsync(Guid allocationPeriodId, CancellationToken cancellationToken)
    {
        var candidates = await dormAllocationRepository.ListAcceptedWithoutRoomAsync(allocationPeriodId, cancellationToken);
        var forfeitedUserIds = new List<Guid>();

        foreach (var allocation in candidates)
        {
            allocation.Forfeit();
            forfeitedUserIds.Add(allocation.UserId);
        }

        if (forfeitedUserIds.Count > 0)
            await dormAllocationRepository.SaveChangesAsync(cancellationToken);

        return forfeitedUserIds;
    }
}
