namespace DwccWorkOrderSystem.Models
{
    public enum UserRole { Requester = 1, Staff = 2, Admin = 3 }

    public enum WorkOrderStatus { Pending = 1, Accepted = 2, Ongoing = 3, Completed = 4, Cancelled = 5 }

    public enum Priority { Low = 1, Medium = 2, High = 3, Urgent = 4 }
}
