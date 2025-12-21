using SignalRProject.Services;

namespace HotelRoomManagement.Services;

public class RoomService
{
    private readonly List<Room> _rooms = new();
    private readonly object _lock = new();

    public RoomService()
    {
        // Initialize with sample rooms
        _rooms.AddRange(new[]
        {
            new Room { Id = 1, RoomNumber = "101", Type = "Standard", PricePerNight = 100, Status = RoomStatus.Available, AvailableCount = 5 },
            new Room { Id = 2, RoomNumber = "102", Type = "Standard", PricePerNight = 100, Status = RoomStatus.Available, AvailableCount = 3 },
            new Room { Id = 3, RoomNumber = "201", Type = "Deluxe", PricePerNight = 150, Status = RoomStatus.Available, AvailableCount = 4 },
            new Room { Id = 4, RoomNumber = "202", Type = "Deluxe", PricePerNight = 150, Status = RoomStatus.Available, AvailableCount = 2 },
            new Room { Id = 5, RoomNumber = "301", Type = "Suite", PricePerNight = 250, Status = RoomStatus.Available, AvailableCount = 3 },
            new Room { Id = 6, RoomNumber = "302", Type = "Suite", PricePerNight = 250, Status = RoomStatus.Available, AvailableCount = 1 },
            new Room { Id = 7, RoomNumber = "401", Type = "Presidential", PricePerNight = 500, Status = RoomStatus.Available, AvailableCount = 2 },
            new Room { Id = 8, RoomNumber = "103", Type = "Standard", PricePerNight = 100, Status = RoomStatus.Available, AvailableCount = 0 },
        });
    }

    public List<Room> GetAllRooms()
    {
        lock (_lock)
        {
            return _rooms.ToList();
        }
    }

    public Room? GetRoomById(int id)
    {
        lock (_lock)
        {
            return _rooms.FirstOrDefault(r => r.Id == id);
        }
    }

    public bool StartBooking(int roomId, string userName)
    {
        lock (_lock)
        {
            var room = _rooms.FirstOrDefault(r => r.Id == roomId);
            if (room == null || room.Status == RoomStatus.Maintenance || room.AvailableCount <= 0)
                return false;

            room.Status = RoomStatus.Booking;
            room.CurrentBookingUser = userName;
            return true;
        }
    }

    public bool CompleteBooking(int roomId, string userName)
    {
        lock (_lock)
        {
            var room = _rooms.FirstOrDefault(r => r.Id == roomId);
            if (room == null || room.Status != RoomStatus.Booking || room.CurrentBookingUser != userName)
                return false;

            room.BookingHistory.Add(new BookingHistory
            {
                UserName = userName,
                BookedAt = DateTime.Now
            });

            room.Status = RoomStatus.Available;
            room.BookedBy = userName;
            room.BookedAt = DateTime.Now;
            room.AvailableCount--;
            room.CurrentBookingUser = null;
            return true;
        }
    }

    //public bool CancelBooking(int roomId, string userName)
    //{
    //    lock (_lock)
    //    {
    //        var room = _rooms.FirstOrDefault(r => r.Id == roomId);
    //        if (room == null)
    //            return false;

    //        // Only the user who started booking can cancel it
    //        if (room.Status == RoomStatus.Booking && room.CurrentBookingUser != userName)
    //            return false;

    //        room.Status = RoomStatus.Available;
    //        room.BookedBy = null;
    //        room.BookedAt = null;
    //        room.CurrentBookingUser = null;
    //        return true;
    //    }
    //}

    public bool SetMaintenance(int roomId, bool isMaintenance)
    {
        lock (_lock)
        {
            var room = _rooms.FirstOrDefault(r => r.Id == roomId);
            if (room == null)
                return false;

            room.Status = isMaintenance ? RoomStatus.Maintenance : RoomStatus.Available;
            room.BookedBy = null;
            room.BookedAt = null;
            room.CurrentBookingUser = null;
            return true;
        }
    }
}