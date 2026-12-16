namespace DwccWorkOrderSystem.Models
{
    // All dates are stored and shown in Philippine time (UTC+8), wherever the server runs.
    public static class AppClock
    {
        public static DateTime Now => DateTime.UtcNow.AddHours(8);
        public static DateTime Today => Now.Date;
    }
}
