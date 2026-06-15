using Aura.Application.Common.Interfaces;
using Aura.Domain.Entities;
using Aura.Domain.Enums;
using Aura.Infrastructure.Allocation;
using FluentAssertions;
using NSubstitute;

namespace Aura.Tests.Application.RoomAssignments.Services;

public class RoomAssignmentServiceGroupTests
{
    private readonly Guid _periodId = Guid.NewGuid();
    private readonly Guid _dormId = Guid.NewGuid();

    // ─── Phase 1: keep the whole group together (best-fit on free space) ───

    [Fact]
    public async Task PlaceGroupAsync_NobodyPlaced_SeatsWholeGroupInOneRoom()
    {
        var leader = Guid.NewGuid();
        var member2 = Guid.NewGuid();
        var room = Room.Create("101", _dormId, 1, 2, Gender.Female);
        var group = MakeGroup(leader, member2);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { room });
        StubOccupancy(deps, new Dictionary<Guid, int>());

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        result.Should().HaveCount(2);
        result.Should().AllSatisfy(a => a.RoomId.Should().Be(room.Id));
    }

    [Fact]
    public async Task PlaceGroupAsync_BestFit_PrefersTighterRoomThatStillFits()
    {
        var leader = Guid.NewGuid();
        var member2 = Guid.NewGuid();
        var tight = Room.Create("101", _dormId, 1, 2, Gender.Female);
        var big = Room.Create("102", _dormId, 1, 4, Gender.Female);
        var group = MakeGroup(leader, member2);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { big, tight });
        StubOccupancy(deps, new Dictionary<Guid, int>());

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        result.Should().HaveCount(2);
        result.Should().AllSatisfy(a => a.RoomId.Should().Be(tight.Id));
    }

    [Fact]
    public async Task PlaceGroupAsync_BestFit_PrefersPartiallyOccupiedOverEmpty()
    {
        var leader = Guid.NewGuid();
        var member2 = Guid.NewGuid();
        var partial = Room.Create("101", _dormId, 1, 3, Gender.Female); // 1 occupied -> 2 free
        var empty = Room.Create("102", _dormId, 1, 3, Gender.Female);   // 3 free
        var group = MakeGroup(leader, member2);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { empty, partial });
        StubOccupancy(deps, new Dictionary<Guid, int> { [partial.Id] = 1, [empty.Id] = 0 });

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        result.Should().HaveCount(2);
        result.Should().AllSatisfy(a => a.RoomId.Should().Be(partial.Id));
    }

    [Fact]
    public async Task PlaceGroupAsync_ExactFit_PrefersRoomSizedToTheGroup()
    {
        var leader = Guid.NewGuid();
        var m2 = Guid.NewGuid();
        var m3 = Guid.NewGuid();
        var three = Room.Create("101", _dormId, 1, 3, Gender.Female);
        var four = Room.Create("102", _dormId, 1, 4, Gender.Female);
        var group = MakeGroup(leader, m2, m3);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { four, three });
        StubOccupancy(deps, new Dictionary<Guid, int>());

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        result.Should().HaveCount(3);
        result.Should().AllSatisfy(a => a.RoomId.Should().Be(three.Id));
    }

    [Fact]
    public async Task PlaceGroupAsync_LeaderAlreadyPlaced_GroupJoinsLeaderRoomWithoutMoving()
    {
        var leader = Guid.NewGuid();
        var member2 = Guid.NewGuid();
        var leaderRoom = Room.Create("101", _dormId, 1, 2, Gender.Female);
        var emptyRoom = Room.Create("102", _dormId, 1, 2, Gender.Female);
        var leaderAssignment = RoomAssignment.Create(leader, leaderRoom.Id, _periodId);
        var group = MakeGroup(leader, member2);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { leaderRoom, emptyRoom });
        StubOccupancy(deps, new Dictionary<Guid, int> { [leaderRoom.Id] = 1, [emptyRoom.Id] = 0 });
        deps.AssignmentRepo.FindByUserAndPeriodAsync(leader, _periodId, Arg.Any<CancellationToken>())
            .Returns(leaderAssignment);

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        result.Should().HaveCount(1);
        result[0].UserId.Should().Be(member2);
        result[0].RoomId.Should().Be(leaderRoom.Id);
        deps.AssignmentRepo.DidNotReceive().Remove(Arg.Any<RoomAssignment>());
    }

    [Fact]
    public async Task PlaceGroupAsync_MembersInDifferentRooms_ConsolidatesWithOneMove()
    {
        var leader = Guid.NewGuid();
        var member2 = Guid.NewGuid();
        var roomX = Room.Create("101", _dormId, 1, 2, Gender.Female); // leader alone
        var roomY = Room.Create("102", _dormId, 1, 2, Gender.Female); // member2 alone
        var leaderAssignment = RoomAssignment.Create(leader, roomX.Id, _periodId);
        var member2Assignment = RoomAssignment.Create(member2, roomY.Id, _periodId);
        var group = MakeGroup(leader, member2);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { roomX, roomY });
        StubOccupancy(deps, new Dictionary<Guid, int> { [roomX.Id] = 1, [roomY.Id] = 1 });
        deps.AssignmentRepo.FindByUserAndPeriodAsync(leader, _periodId, Arg.Any<CancellationToken>())
            .Returns(leaderAssignment);
        deps.AssignmentRepo.FindByUserAndPeriodAsync(member2, _periodId, Arg.Any<CancellationToken>())
            .Returns(member2Assignment);

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        // Both rooms tie on free space; the lower room number (X) wins. member2 moves out of Y into X.
        result.Should().HaveCount(1);
        result[0].UserId.Should().Be(member2);
        result[0].RoomId.Should().Be(roomX.Id);
        deps.AssignmentRepo.Received(1).Remove(member2Assignment);
    }

    [Fact]
    public async Task PlaceGroupAsync_EqualFreeSpace_TieBreaksByRoomNumber()
    {
        var leader = Guid.NewGuid();
        var member2 = Guid.NewGuid();
        var lower = Room.Create("101", _dormId, 1, 3, Gender.Female);  // 1 occupied -> 2 free
        var higher = Room.Create("202", _dormId, 1, 2, Gender.Female); // empty -> 2 free
        var group = MakeGroup(leader, member2);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { higher, lower });
        StubOccupancy(deps, new Dictionary<Guid, int> { [lower.Id] = 1, [higher.Id] = 0 });

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        result.Should().HaveCount(2);
        result.Should().AllSatisfy(a => a.RoomId.Should().Be(lower.Id));
    }

    // ─── Phase 2: can't fit together → scatter, largest rooms first ───

    [Fact]
    public async Task PlaceGroupAsync_CannotFitTogether_ScattersAcrossRooms()
    {
        var leader = Guid.NewGuid();
        var member2 = Guid.NewGuid();
        var roomX = Room.Create("101", _dormId, 1, 2, Gender.Female); // 1 stranger -> 1 free
        var roomY = Room.Create("102", _dormId, 1, 2, Gender.Female); // 1 stranger -> 1 free
        var group = MakeGroup(leader, member2);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { roomX, roomY });
        StubOccupancy(deps, new Dictionary<Guid, int> { [roomX.Id] = 1, [roomY.Id] = 1 });

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        result.Should().HaveCount(2);
        result.Select(a => a.RoomId).Should().BeEquivalentTo(new[] { roomX.Id, roomY.Id });
    }

    [Fact]
    public async Task PlaceGroupAsync_CannotFitTogether_PacksLargestRoomsFirst()
    {
        var leader = Guid.NewGuid();
        var m2 = Guid.NewGuid();
        var m3 = Guid.NewGuid();
        var m4 = Guid.NewGuid();
        var bigger = Room.Create("101", _dormId, 1, 3, Gender.Female);  // empty -> 3 free
        var smaller = Room.Create("102", _dormId, 1, 3, Gender.Female); // 1 stranger -> 2 free
        var group = MakeGroup(leader, m2, m3, m4);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { smaller, bigger });
        StubOccupancy(deps, new Dictionary<Guid, int> { [smaller.Id] = 1, [bigger.Id] = 0 });

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        result.Should().HaveCount(4);
        result.Where(a => a.RoomId == bigger.Id).Should().HaveCount(3);
        result.Where(a => a.RoomId == smaller.Id).Should().HaveCount(1);
    }

    [Fact]
    public async Task PlaceGroupAsync_NotEnoughBedsForEveryone_PlacesWhoItCan()
    {
        var leader = Guid.NewGuid();
        var m2 = Guid.NewGuid();
        var m3 = Guid.NewGuid();
        var room = Room.Create("101", _dormId, 1, 2, Gender.Female); // only 2 beds for a group of 3
        var group = MakeGroup(leader, m2, m3);

        var (service, deps) = BuildService();
        StubGroup(deps, group, leader);
        deps.RoomRepo.ListByDormitoryAndGenderAsync(_dormId, Arg.Any<Gender>(), Arg.Any<CancellationToken>())
            .Returns(new List<Room> { room });
        StubOccupancy(deps, new Dictionary<Guid, int>());

        var result = await service.PlaceGroupAsync(group.Id, CancellationToken.None);

        result.Should().HaveCount(2);
        result.Should().AllSatisfy(a => a.RoomId.Should().Be(room.Id));
    }

    // ─── helpers ───

    private RoommateGroup MakeGroup(Guid leader, params Guid[] otherMembers)
    {
        var group = RoommateGroup.Create(_periodId, _dormId, leader, otherMembers.Length + 1);
        foreach (var member in otherMembers)
            group.AddMember(member);
        group.Lock();
        return group;
    }

    private static void StubGroup(TestDeps deps, RoommateGroup group, Guid leaderId)
    {
        deps.GroupRepo.FindByIdAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);
        var leaderUser = User.Create("leader@uaic.ro", "h");
        leaderUser.SetGender(Gender.Female);
        deps.UserRepo.FindByIdAsync(leaderId, Arg.Any<CancellationToken>()).Returns(leaderUser);
    }

    private void StubOccupancy(TestDeps deps, Dictionary<Guid, int> occupancy)
    {
        deps.AssignmentRepo.GetOccupancyForDormitoryAsync(_dormId, _periodId, Arg.Any<CancellationToken>())
            .Returns(occupancy);
    }

    private record TestDeps(
        IRoomRepository RoomRepo,
        IDormAllocationRepository AllocRepo,
        IRoomAssignmentRepository AssignmentRepo,
        IUserRepository UserRepo,
        IRoommateGroupRepository GroupRepo);

    private static (RoomAssignmentService service, TestDeps deps) BuildService()
    {
        var deps = new TestDeps(
            Substitute.For<IRoomRepository>(),
            Substitute.For<IDormAllocationRepository>(),
            Substitute.For<IRoomAssignmentRepository>(),
            Substitute.For<IUserRepository>(),
            Substitute.For<IRoommateGroupRepository>());
        var service = new RoomAssignmentService(
            deps.RoomRepo, deps.AllocRepo, deps.AssignmentRepo, deps.UserRepo, deps.GroupRepo);
        return (service, deps);
    }
}
