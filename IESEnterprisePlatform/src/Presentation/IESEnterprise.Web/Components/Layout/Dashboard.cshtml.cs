using Microsoft.AspNetCore.Mvc.RazorPages;

public class DashboardModel : PageModel
{
    public string UserName { get; set; } = "Alex";
    public string SelectedPeriod { get; set; } = "30d";

    public List<KpiCard> KpiCards { get; set; } = new();
    public List<TrafficSource> TrafficSources { get; set; } = new();
    public List<ActivityItem> RecentActivities { get; set; } = new();
    public List<OrderItem> RecentOrders { get; set; } = new();
    public List<string> RevenueLabels { get; set; } = new();
    public List<decimal> RevenueData { get; set; } = new();

    public void OnGet()
    {
        KpiCards = new List<KpiCard>
        {
            new()
            {
                Label = "Total Revenue",
                Value = "$48,295",
                TrendUp = true,
                TrendPercentage = 12.5m,
                IconPath = "M10 2a8 8 0 100 16 8 8 0 000-16zM7 10h6M10 7v6",
                IconColor = "#4f46e5",
                IconBackground = "#eef2ff"
            },
            new()
            {
                Label = "Active Users",
                Value = "2,847",
                TrendUp = true,
                TrendPercentage = 8.2m,
                IconPath = "M14 17a4 4 0 00-8 0M10 11a3 3 0 100-6 3 3 0 000 6z",
                IconColor = "#059669",
                IconBackground = "#ecfdf5"
            },
            new()
            {
                Label = "Orders",
                Value = "1,024",
                TrendUp = false,
                TrendPercentage = 3.1m,
                IconPath = "M3 3h14l-1.5 9H4.5L3 3zM7 17a1 1 0 100-2 1 1 0 000 2zM14 17a1 1 0 100-2 1 1 0 000 2z",
                IconColor = "#d97706",
                IconBackground = "#fffbeb"
            },
            new()
            {
                Label = "Conversion",
                Value = "3.24%",
                TrendUp = true,
                TrendPercentage = 1.8m,
                IconPath = "M3 17l4-4 3 3 7-7M14 6h3v3",
                IconColor = "#dc2626",
                IconBackground = "#fef2f2"
            }
        };

        TrafficSources = new List<TrafficSource>
        {
            new() { Name = "Direct",         Percentage = 38, Color = "#4f46e5" },
            new() { Name = "Organic Search",  Percentage = 28, Color = "#06b6d4" },
            new() { Name = "Social Media",    Percentage = 19, Color = "#8b5cf6" },
            new() { Name = "Referral",        Percentage = 10, Color = "#f59e0b" },
            new() { Name = "Email",           Percentage = 5,  Color = "#10b981" }
        };

        RecentActivities = new List<ActivityItem>
        {
            new() { UserName = "Sarah Chen",     Initials = "SC", AvatarColor = "#4f46e5", Action = "placed a new order #1082",      TimeAgo = "2 minutes ago" },
            new() { UserName = "Marcus Rivera",   Initials = "MR", AvatarColor = "#059669", Action = "updated their profile settings", TimeAgo = "15 minutes ago" },
            new() { UserName = "Priya Sharma",    Initials = "PS", AvatarColor = "#d97706", Action = "submitted a support ticket",     TimeAgo = "1 hour ago" },
            new() { UserName = "James O'Brien",   Initials = "JO", AvatarColor = "#dc2626", Action = "completed onboarding",           TimeAgo = "2 hours ago" },
            new() { UserName = "Aisha Patel",     Initials = "AP", AvatarColor = "#8b5cf6", Action = "upgraded to Pro plan",            TimeAgo = "4 hours ago" }
        };

        RecentOrders = new List<OrderItem>
        {
            new() { Id = "#ORD-1082", CustomerName = "Sarah Chen",    CustomerInitials = "SC", AvatarColor = "#4f46e5", Product = "Pro Subscription",  Amount = 299.00m, Status = "Completed" },
            new() { Id = "#ORD-1081", CustomerName = "Tom Bradley",   CustomerInitials = "TB", AvatarColor = "#06b6d4", Product = "Team License",      Amount = 899.00m, Status = "Processing" },
            new() { Id = "#ORD-1080", CustomerName = "Lin Wei",       CustomerInitials = "LW", AvatarColor = "#8b5cf6", Product = "Enterprise Add-on", Amount = 1249.00m, Status = "Completed" },
            new() { Id = "#ORD-1079", CustomerName = "Eva Martinez",  CustomerInitials = "EM", AvatarColor = "#f59e0b", Product = "Pro Subscription",  Amount = 299.00m, Status = "Pending" },
            new() { Id = "#ORD-1078", CustomerName = "David Park",    CustomerInitials = "DP", AvatarColor = "#059669", Product = "Starter Plan",      Amount = 49.00m,  Status = "Completed" },
            new() { Id = "#ORD-1077", CustomerName = "Nadia Kowalski",CustomerInitials = "NK", AvatarColor = "#dc2626", Product = "Team License",      Amount = 899.00m, Status = "Cancelled" }
        };

        RevenueLabels = new List<string>
        {
            "Jan", "Feb", "Mar", "Apr", "May", "Jun",
            "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"
        };

        RevenueData = new List<decimal>
        {
            18500, 22300, 19800, 27400, 25100, 31200,
            29800, 35600, 33100, 38900, 42500, 48295
        };
    }
}

public class KpiCard
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
    public bool TrendUp { get; set; }
    public decimal TrendPercentage { get; set; }
    public string IconPath { get; set; } = "";
    public string IconColor { get; set; } = "";
    public string IconBackground { get; set; } = "";
}

public class TrafficSource
{
    public string Name { get; set; } = "";
    public int Percentage { get; set; }
    public string Color { get; set; } = "";
}

public class ActivityItem
{
    public string UserName { get; set; } = "";
    public string Initials { get; set; } = "";
    public string AvatarColor { get; set; } = "";
    public string Action { get; set; } = "";
    public string TimeAgo { get; set; } = "";
}

public class OrderItem
{
    public string Id { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerInitials { get; set; } = "";
    public string AvatarColor { get; set; } = "";
    public string Product { get; set; } = "";
    public decimal Amount { get; set; }
    public string Status { get; set; } = "";
}
