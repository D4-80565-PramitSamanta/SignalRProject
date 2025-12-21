using HotelRoomManagement.Services;
using Microsoft.AspNetCore.SignalR;
using SignalRProject.Services;

namespace HotelRoomManagement.Hubs;

public class RoomHub : Hub
{
    private readonly RoomService _roomService;
    private static readonly Dictionary<string, bool> _adminConnections = new();
    private static readonly Dictionary<string, string> _userNames = new(); // ConnectionId -> UserName

    public RoomHub(RoomService roomService)
    {
        _roomService = roomService;
    }

    public async Task JoinAsAdmin(string adminPassword)
    {
        // Simple password check (in production, use proper authentication)
        if (adminPassword == "admin123")
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
            _adminConnections[Context.ConnectionId] = true;
            await Clients.Caller.SendAsync("AdminAccessGranted");
            await GetAllRooms();
        }
        else
        {
            await Clients.Caller.SendAsync("AdminAccessDenied");
        }
    }

    public async Task JoinAsGuest(string userName)
    {
        _adminConnections[Context.ConnectionId] = false;
        _userNames[Context.ConnectionId] = userName;
        await GetAllRooms();
    }

    public async Task GetAllRooms()
    {
        var rooms = _roomService.GetAllRooms();
        var isAdmin = _adminConnections.ContainsKey(Context.ConnectionId) && _adminConnections[Context.ConnectionId];

        if (!isAdmin)
        {
            // Guests see limited info - hide who booked the room and current booking user
            rooms = rooms.Select(r => new Room
            {
                Id = r.Id,
                RoomNumber = r.RoomNumber,
                Type = r.Type,
                PricePerNight = r.PricePerNight,
                Status = r.Status,
                AvailableCount = r.AvailableCount,
                BookedBy = null,
                BookedAt = null,
                CurrentBookingUser = null,
                BookingHistory = null
            }).ToList();
        }

        await Clients.Caller.SendAsync("ReceiveRooms", rooms);
    }

    public async Task StartBooking(int roomId, string userName)
    {
        var isAdmin = _adminConnections.ContainsKey(Context.ConnectionId) && _adminConnections[Context.ConnectionId];

        // Admins cannot book
        if (isAdmin)
        {
            await Clients.Caller.SendAsync("BookingFailed", roomId, "Admins cannot book rooms");
            return;
        }

        var success = _roomService.StartBooking(roomId, userName);
        if (success)
        {
            var room = _roomService.GetRoomById(roomId);

            // Send notification to admins with full details including who is booking
            await Clients.Group("Admins").SendAsync("RoomStatusChanged", room, $"{userName} is booking room {room.RoomNumber}");

            // Send notification to the booking user
            await Clients.Caller.SendAsync("RoomStatusChanged", room, $"You are booking room {room.RoomNumber}");

            // Send limited details to other guests (hide who is booking)
            var guestRoom = new Room
            {
                Id = room.Id,
                RoomNumber = room.RoomNumber,
                Type = room.Type,
                PricePerNight = room.PricePerNight,
                Status = room.Status,
                AvailableCount = room.AvailableCount,
                BookedBy = null,
                BookedAt = null,
                CurrentBookingUser = null
            };

            var adminConnIds = _adminConnections.Where(kv => kv.Value).Select(kv => kv.Key).ToList();
            adminConnIds.Add(Context.ConnectionId); // Also exclude the caller

            await Clients.AllExcept(adminConnIds).SendAsync("RoomStatusChanged", guestRoom, $"Room {room.RoomNumber} is being booked");
        }
        else
        {
            var room = _roomService.GetRoomById(roomId);
            if (room?.AvailableCount <= 0)
            {
                await Clients.Caller.SendAsync("BookingFailed", roomId, "No rooms available");
            }
            else
            {
                await Clients.Caller.SendAsync("BookingFailed", roomId, "Room is not available");
            }
        }
    }

    public async Task CompleteBooking(int roomId)
    {
        var userName = _userNames.ContainsKey(Context.ConnectionId) ? _userNames[Context.ConnectionId] : "Guest";
        var success = _roomService.CompleteBooking(roomId, userName);

        if (success)
        {
            var room = _roomService.GetRoomById(roomId);
            await BroadcastRoomUpdate(room, $"Room {room.RoomNumber} has been booked");
        }
        else
        {
            await Clients.Caller.SendAsync("BookingFailed", roomId, "Only the user who started booking can complete it");
        }
    }

    //public async Task CancelBooking(int roomId)
    //{
    //    var isAdmin = _adminConnections.ContainsKey(Context.ConnectionId) && _adminConnections[Context.ConnectionId];

    //    // Only admins can cancel booked rooms
    //    if (!isAdmin)
    //    {
    //        var room = _roomService.GetRoomById(roomId);
    //        if (room?.Status == RoomStatus.Booked)
    //        {
    //            await Clients.Caller.SendAsync("BookingFailed", roomId, "Only admins can check out booked rooms");
    //            return;
    //        }
    //    }

    //    var userName = _userNames.ContainsKey(Context.ConnectionId) ? _userNames[Context.ConnectionId] : "Guest";
    //    var success = _roomService.CancelBooking(roomId, isAdmin ? "" : userName);

    //    if (success)
    //    {
    //        var room = _roomService.GetRoomById(roomId);
    //        await BroadcastRoomUpdate(room, $"Room {room.RoomNumber} is now available");
    //    }
    //    else
    //    {
    //        await Clients.Caller.SendAsync("BookingFailed", roomId, "You can only cancel your own booking");
    //    }
    //}

    public async Task SetMaintenance(int roomId, bool isMaintenance)
    {
        var isAdmin = _adminConnections.ContainsKey(Context.ConnectionId) && _adminConnections[Context.ConnectionId];

        // Only admins can set maintenance
        if (!isAdmin)
        {
            await Clients.Caller.SendAsync("BookingFailed", roomId, "Only admins can manage maintenance");
            return;
        }

        var success = _roomService.SetMaintenance(roomId, isMaintenance);
        if (success)
        {
            var room = _roomService.GetRoomById(roomId);
            var message = isMaintenance ? $"Room {room.RoomNumber} is under maintenance" : $"Room {room.RoomNumber} is available";
            await BroadcastRoomUpdate(room, message);
        }
    }

    private async Task BroadcastRoomUpdate(Room room, string notificationMessage)
    {
        // Send full details to admins
        await Clients.Group("Admins").SendAsync("RoomStatusChanged", room, notificationMessage);

        // Send limited details to guests
        var guestRoom = new Room
        {
            Id = room.Id,
            RoomNumber = room.RoomNumber,
            Type = room.Type,
            PricePerNight = room.PricePerNight,
            Status = room.Status,
            AvailableCount = room.AvailableCount,
            BookedBy = null,
            BookedAt = null,
            CurrentBookingUser = null
        };

        await Clients.AllExcept(_adminConnections.Where(kv => kv.Value).Select(kv => kv.Key).ToList())
            .SendAsync("RoomStatusChanged", guestRoom, notificationMessage);
    }

    public override async Task OnConnectedAsync()
    {
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _adminConnections.Remove(Context.ConnectionId);
        _userNames.Remove(Context.ConnectionId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "Admins");
        await base.OnDisconnectedAsync(exception);
    }
}