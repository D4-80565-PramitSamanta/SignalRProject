namespace SignalRProject.Services
{

    public class Room
    {
        public int Id { get; set; }
        public string RoomNumber { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public decimal PricePerNight { get; set; }
        public RoomStatus Status { get; set; }
        public string? BookedBy { get; set; }
        public DateTime? BookedAt { get; set; }
        public int AvailableCount { get; set; } = 5; // Number of available rooms
        public string? CurrentBookingUser { get; set; } // Who is currently in booking process
        public List<BookingHistory> BookingHistory { get; set; } = new();
    }

    public class BookingHistory
    {
        public string UserName { get; set; }
        public DateTime BookedAt { get; set; }
    }

    public enum RoomStatus
    {
        Available,
        Booking, // Someone is in the process of booking
        Booked,
        Maintenance
    }

}