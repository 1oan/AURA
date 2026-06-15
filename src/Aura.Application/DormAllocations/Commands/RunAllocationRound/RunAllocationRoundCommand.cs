using Aura.Application.Common.Events;
using Aura.Application.Common.Interfaces;
using Aura.Domain.Entities;
using Aura.Domain.Enums;
using Aura.Domain.Exceptions;
using MediatR;

namespace Aura.Application.DormAllocations.Commands.RunAllocationRound;

public record RunAllocationRoundCommand(Guid AllocationPeriodId, int Round) : IRequest;

public class RunAllocationRoundCommandHandler(
    IAllocationPeriodRepository allocationPeriodRepository,
    IDormAllocationRepository dormAllocationRepository,
    IDormPreferenceRepository dormPreferenceRepository,
    IStudentRecordRepository studentRecordRepository,
    IUserRepository userRepository,
    IUpgradeRequestRepository upgradeRequestRepository,
    IPublisher publisher) : IRequestHandler<RunAllocationRoundCommand>
{
    public async Task Handle(RunAllocationRoundCommand request, CancellationToken cancellationToken)
    {
        var period = await allocationPeriodRepository.FindByIdAsync(request.AllocationPeriodId, cancellationToken)
            ?? throw new NotFoundException("Allocation period not found.");

        if (period.Status != AllocationPeriodStatus.Allocating)
            throw new DomainException("Allocation can only run while the period is in Allocating state.");

        var pool = new List<RoundCandidate>();
        pool.AddRange(await BuildNewcomerCandidatesAsync(request.AllocationPeriodId, cancellationToken));
        pool.AddRange(await BuildUpgradeCandidatesAsync(request.AllocationPeriodId, cancellationToken));
        if (pool.Count == 0)
            return;

        // Single merit queue: a student's points decide, whether they are waiting for a first
        // spot or holding one and asking for a better dorm. On equal points, whoever entered
        // their queue first (preference submission vs upgrade request) wins.
        pool.Sort((a, b) =>
        {
            var pointsCmp = b.Record.Points.CompareTo(a.Record.Points);
            if (pointsCmp != 0) return pointsCmp;
            var entryCmp = a.EnteredAt.CompareTo(b.EnteredAt);
            if (entryCmp != 0) return entryCmp;
            return string.Compare(a.Record.MatriculationCode, b.Record.MatriculationCode, StringComparison.Ordinal);
        });

        // A move frees the upgrader's old spot mid-round, so we re-walk the remaining
        // candidates (still in merit order) until a full pass serves nobody.
        var remaining = new List<RoundCandidate>(pool);
        var progress = true;
        while (progress && remaining.Count > 0)
        {
            progress = false;
            foreach (var candidate in remaining.ToList())
            {
                if (!await TryServeAsync(candidate, request, cancellationToken))
                    continue;
                remaining.Remove(candidate);
                progress = true;
            }
        }
    }

    private async Task<List<RoundCandidate>> BuildNewcomerCandidatesAsync(
        Guid periodId, CancellationToken cancellationToken)
    {
        var candidates = new List<RoundCandidate>();

        var records = await studentRecordRepository.GetByPeriodAsync(periodId, cancellationToken);
        if (records.Count == 0)
            return candidates;

        var userIds = records
            .Where(r => r.UserId.HasValue)
            .Select(r => r.UserId!.Value)
            .Distinct()
            .ToList();
        if (userIds.Count == 0)
            return candidates;

        var users = await userRepository.GetByIdsAsync(userIds, cancellationToken);
        var usersById = users.ToDictionary(u => u.Id);

        var preferences = await dormPreferenceRepository.GetByPeriodAndUsersAsync(periodId, userIds, cancellationToken);
        var preferencesByUser = preferences
            .GroupBy(p => p.UserId)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Rank).ToList());

        foreach (var record in records)
        {
            if (record.UserId is null) continue;
            if (!usersById.TryGetValue(record.UserId.Value, out var user)) continue;
            if (!preferencesByUser.TryGetValue(record.UserId.Value, out var prefs) || prefs.Count == 0) continue;
            if (user.FacultyId is null || user.Gender is null) continue;

            var existing = await dormAllocationRepository.FindActiveByUserAndPeriodAsync(
                record.UserId.Value, periodId, cancellationToken);
            if (existing is not null) continue;

            var anyTerminal = await dormAllocationRepository.HasTerminalForUserAndPeriodAsync(
                record.UserId.Value, periodId, cancellationToken);
            if (anyTerminal) continue;

            candidates.Add(new RoundCandidate(
                user, record,
                EnteredAt: prefs[0].CreatedAt,
                DormWalk: prefs.Select(p => p.DormitoryId).ToList(),
                Request: null,
                CurrentAllocation: null));
        }

        return candidates;
    }

    private async Task<List<RoundCandidate>> BuildUpgradeCandidatesAsync(
        Guid periodId, CancellationToken cancellationToken)
    {
        var candidates = new List<RoundCandidate>();

        var requests = await upgradeRequestRepository.GetActiveForPeriodAsync(periodId, cancellationToken);
        if (requests.Count == 0)
            return candidates;

        var userIds = requests.Select(r => r.UserId).Distinct().ToList();
        var users = await userRepository.GetByIdsAsync(userIds, cancellationToken);
        var usersById = users.ToDictionary(u => u.Id);

        var records = await studentRecordRepository.GetByPeriodAndUsersAsync(periodId, userIds, cancellationToken);
        var recordsByUser = records
            .Where(r => r.UserId.HasValue)
            .ToDictionary(r => r.UserId!.Value);

        var activeAllocations = await dormAllocationRepository.GetActiveByUsersAndPeriodAsync(userIds, periodId, cancellationToken);
        var activeByUser = activeAllocations.ToDictionary(a => a.UserId);

        foreach (var request in requests)
        {
            if (!usersById.TryGetValue(request.UserId, out var user)) continue;
            if (user.FacultyId is null || user.Gender is null) continue;
            if (!recordsByUser.TryGetValue(request.UserId, out var record)) continue;
            if (!activeByUser.TryGetValue(request.UserId, out var active)) continue;

            candidates.Add(new RoundCandidate(
                user, record,
                EnteredAt: request.CreatedAt,
                DormWalk: request.Targets.OrderBy(t => t.Rank).Select(t => t.DormitoryId).ToList(),
                Request: request,
                CurrentAllocation: active));
        }

        return candidates;
    }

    private async Task<bool> TryServeAsync(
        RoundCandidate candidate, RunAllocationRoundCommand command, CancellationToken cancellationToken)
    {
        foreach (var dormId in candidate.DormWalk)
        {
            var available = await dormAllocationRepository.GetAvailableCapacityAsync(
                dormId, candidate.User.FacultyId!.Value, candidate.User.Gender!.Value,
                command.AllocationPeriodId, cancellationToken);
            if (available < 1) continue;

            if (candidate.Request is null)
                await ServeNewcomerAsync(candidate, dormId, command, cancellationToken);
            else
                await ServeUpgraderAsync(candidate, dormId, command, cancellationToken);
            return true;
        }
        return false;
    }

    private async Task ServeNewcomerAsync(
        RoundCandidate candidate, Guid dormId, RunAllocationRoundCommand command, CancellationToken cancellationToken)
    {
        var allocation = DormAllocation.Create(
            candidate.User.Id, dormId, command.AllocationPeriodId, command.Round);
        await dormAllocationRepository.AddAsync(allocation, cancellationToken);
        await dormAllocationRepository.SaveChangesAsync(cancellationToken);

        await publisher.Publish(new AllocationCreatedEvent(
            allocation.Id, candidate.User.Id, dormId, command.AllocationPeriodId, command.Round),
            cancellationToken);
    }

    private async Task ServeUpgraderAsync(
        RoundCandidate candidate, Guid dormId, RunAllocationRoundCommand command, CancellationToken cancellationToken)
    {
        var oldDormId = candidate.CurrentAllocation!.DormitoryId;
        candidate.CurrentAllocation.Replace();

        // The student explicitly asked for this dorm, so the new allocation skips Pending.
        var newAllocation = DormAllocation.Create(
            candidate.User.Id, dormId, command.AllocationPeriodId, command.Round);
        newAllocation.Accept();
        await dormAllocationRepository.AddAsync(newAllocation, cancellationToken);

        candidate.Request!.Fulfill();

        await dormAllocationRepository.SaveChangesAsync(cancellationToken);
        await upgradeRequestRepository.SaveChangesAsync(cancellationToken);

        await publisher.Publish(
            new AllocationReplacedEvent(candidate.User.Id, oldDormId, dormId, command.AllocationPeriodId),
            cancellationToken);
    }

    private sealed record RoundCandidate(
        User User,
        StudentRecord Record,
        DateTime EnteredAt,
        IReadOnlyList<Guid> DormWalk,
        UpgradeRequest? Request,
        DormAllocation? CurrentAllocation);
}
