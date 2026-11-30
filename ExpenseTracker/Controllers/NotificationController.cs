using ExpenseTracker.Data;
using ExpenseTracker.Models;
using ExpenseTracker.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Controllers
{
    public class NotificationController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly NotificationService _notificationService;

        public NotificationController(ApplicationDbContext context, NotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        [HttpGet]
        public async Task<IActionResult> GetUnreadCount()
        {
            try
            {
                int transactionNotificationsCount = await _context.Notifications
                    .Where(n => !n.IsRead && n.Type == NotificationType.TransactionAdded)
                    .CountAsync();

                bool weeklyReportExists = await _context.Notifications
                    .AnyAsync(n => !n.IsRead && n.Type == NotificationType.WeeklyReport);

                return Json(new
                {
                    success = true,
                    transactionCount = transactionNotificationsCount,
                    hasWeeklyReport = weeklyReportExists
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetDropdownItems(NotificationType type)
        {
            try
            {
                if (type == NotificationType.TransactionAdded)
                {
                    var items = await _context.Notifications
                        .AsNoTracking()
                        .Where(n => !n.IsRead && n.Type == NotificationType.TransactionAdded)
                        .OrderByDescending(n => n.CreatedAt)
                        .Take(15)
                        .Select(n => new
                        {
                            id = n.Id,
                            title = n.Message,
                            subtitle = string.Empty,
                            date = n.CreatedAt.ToString("dd.MM HH:mm"),
                            url = Url.Action("Index", "Notification")
                        })
                        .ToListAsync();

                    return Json(new { success = true, items });
                }

                List<Notification> rawReports = await _context.Notifications
                    .AsNoTracking()
                    .Where(n => n.Type == NotificationType.WeeklyReport)
                    .OrderByDescending(n => n.CreatedAt)
                    .Take(15)
                    .ToListAsync();

                var compactReports = rawReports
                    .Select(report =>
                    {
                        string[] parts = (report.Message ?? string.Empty)
                            .Split(" | ", StringSplitOptions.RemoveEmptyEntries);

                        string periodTitle = parts.Length > 0
                            ? parts[0].Replace("Raport tygodniowy", "Raport")
                            : "Raport tygodniowy";

                        string compactSummary = parts.Length >= 4
                            ? $"{parts[1]} | {parts[2]} | {parts[3]}"
                            : report.Message ?? string.Empty;

                        return new
                        {
                            id = report.Id,
                            title = periodTitle,
                            subtitle = compactSummary,
                            date = report.CreatedAt.ToString("dd.MM.yyyy"),
                            url = Url.Action("Index", "Notification", new { reportId = report.Id })
                        };
                    })
                    .GroupBy(r => r.title)
                    .Select(g => g.First())
                    .Take(5)
                    .ToList();

                return Json(new { success = true, items = compactReports });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> GenerateWeeklyReport()
        {
            try
            {
                User user = await _context.GetOrCreateDefaultUserAsync();
                await _notificationService.CreateWeeklyReportNotification(user.Id, skipIfExistsForPeriod: false);
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        public async Task<IActionResult> Index()
        {
            List<Notification> notifications = await _context.Notifications
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();

            return View(notifications);
        }

        [HttpPost]
        public async Task<IActionResult> MarkAllAsRead([FromQuery] NotificationType? type = null)
        {
            try
            {
                await _notificationService.MarkAllAsRead(type);
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> MarkReportRead(int id)
        {
            try
            {
                Notification? report = await _context.Notifications.FindAsync(id);
                if (report != null && !report.IsRead)
                {
                    report.IsRead = true;
                    await _context.SaveChangesAsync();
                }

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
    }
}