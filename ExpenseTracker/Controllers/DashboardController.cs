using System.Globalization;
using ExpenseTracker.Data;
using ExpenseTracker.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Controllers
{
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<ActionResult> Index()
        {
            User currentUser = await _context.GetOrCreateDefaultUserAsync();
            int userId = currentUser.Id;

            CultureInfo culture = CultureInfo.CreateSpecificCulture("pl-PL");
            culture.NumberFormat.CurrencyNegativePattern = 1;

            DateTime today = DateTime.Today;
            DateTime firstDayOfMonth = new(today.Year, today.Month, 1);
            DateTime firstDayOfNextMonth = firstDayOfMonth.AddMonths(1);
            DateTime startDate = today.AddDays(-7);
            DateTime endDate = today.AddDays(1);

            var typeTotals = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId && t.Category != null)
                .GroupBy(t => t.Category!.Type)
                .Select(group => new
                {
                    Type = group.Key,
                    Total = group.Sum(t => t.Amount)
                })
                .ToListAsync();

            decimal income = typeTotals.FirstOrDefault(x => x.Type == "Income")?.Total ?? 0m;
            decimal expense = typeTotals.FirstOrDefault(x => x.Type == "Expense")?.Total ?? 0m;
            decimal balance = income - expense;

            decimal currentMonthExpense = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId
                            && t.Category != null
                            && t.Category.Type == "Expense"
                            && t.Date >= firstDayOfMonth
                            && t.Date < firstDayOfNextMonth)
                .SumAsync(t => (decimal?)t.Amount) ?? 0m;

            ViewBag.Income = income.ToString("C2", culture);
            ViewBag.Expense = expense.ToString("C2", culture);
            ViewBag.Balance = balance.ToString("C2", culture);
            ViewBag.CurrentMonthExpense = currentMonthExpense;

            var expenseByCategory = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId && t.Category != null && t.Category.Type == "Expense")
                .GroupBy(t => new { t.Category!.CategoryId, t.Category.Title })
                .Select(group => new
                {
                    categoryTitleWithIcon = group.Key.Title,
                    amount = group.Sum(t => t.Amount)
                })
                .OrderByDescending(item => item.amount)
                .ToListAsync();

            ViewBag.CharData = expenseByCategory
                .Select(item => new
                {
                    item.categoryTitleWithIcon,
                    item.amount,
                    formattedAmount = item.amount.ToString("C2", culture)
                })
                .ToList();

            var dailyTotals = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId
                            && t.Category != null
                            && t.Date >= startDate
                            && t.Date < endDate)
                .GroupBy(t => new { Date = t.Date.Date, t.Category!.Type })
                .Select(group => new
                {
                    group.Key.Date,
                    group.Key.Type,
                    Total = group.Sum(t => t.Amount)
                })
                .ToListAsync();

            ViewBag.ChartData = Enumerable.Range(0, 7)
                .Select(offset =>
                {
                    DateTime currentDay = startDate.AddDays(offset);
                    decimal dayIncome = dailyTotals
                        .Where(x => x.Date == currentDay && x.Type == "Income")
                        .Sum(x => x.Total);
                    decimal dayExpense = dailyTotals
                        .Where(x => x.Date == currentDay && x.Type == "Expense")
                        .Sum(x => x.Total);

                    return new
                    {
                        day = currentDay.ToString("dd-MMM"),
                        income = dayIncome,
                        expense = dayExpense
                    };
                })
                .ToList();

            var recentTransactionsRaw = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId && t.Category != null)
                .OrderByDescending(t => t.Date)
                .ThenByDescending(t => t.TransactionId)
                .Take(5)
                .Select(t => new
                {
                    t.Category!.Title,
                    CategoryIcon = t.Category.Icon,
                    t.Date,
                    t.Amount,
                    CategoryTitleWithIcon = t.Category.Title,
                    CategoryType = t.Category.Type
                })
                .ToListAsync();

            ViewBag.RecentTransactions = recentTransactionsRaw
                .Select(t => new
                {
                    t.Title,
                    t.CategoryIcon,
                    t.Date,
                    t.Amount,
                    FormattedAmount = t.Amount.ToString("C2", culture),
                    t.CategoryTitleWithIcon,
                    t.CategoryType
                })
                .ToList();

            ViewBag.RecentCategories = await _context.Categories
                .AsNoTracking()
                .OrderByDescending(c => c.CategoryId)
                .Take(5)
                .Select(c => new
                {
                    TitleWithIcon = c.Title,
                    c.Icon,
                    c.Type
                })
                .ToListAsync();

            HttpContext.Session.SetString("UserImage", currentUser.DisplayImage ?? string.Empty);
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("WelcomeShown")))
            {
                HttpContext.Session.SetString("WelcomeShown", "true");
                string displayName = !string.IsNullOrWhiteSpace(currentUser.Nickname)
                    ? currentUser.Nickname
                    : !string.IsNullOrWhiteSpace(currentUser.FirstName)
                        ? currentUser.FirstName
                        : "Użytkownik";
                TempData["WelcomeUser"] = displayName;
            }

            return View(currentUser);
        }

        [HttpGet]
        public async Task<IActionResult> Compare(string? month1, string? month2)
        {
            DateTime secondMonthDate = ParseMonthOrDefault(month2, new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
            DateTime firstMonthDate = ParseMonthOrDefault(month1, secondMonthDate.AddMonths(-1));

            CultureInfo culture = CultureInfo.CreateSpecificCulture("pl-PL");

            List<Transaction> firstMonthTransactions = await _context.Transactions
                .AsNoTracking()
                .Include(t => t.Category)
                .Where(t => t.Date.Year == firstMonthDate.Year && t.Date.Month == firstMonthDate.Month)
                .ToListAsync();

            List<Transaction> secondMonthTransactions = await _context.Transactions
                .AsNoTracking()
                .Include(t => t.Category)
                .Where(t => t.Date.Year == secondMonthDate.Year && t.Date.Month == secondMonthDate.Month)
                .ToListAsync();

            decimal m1Expense = firstMonthTransactions
                .Where(t => t.Category != null && t.Category.Type == "Expense")
                .Sum(t => t.Amount);

            decimal m1Income = firstMonthTransactions
                .Where(t => t.Category != null && t.Category.Type == "Income")
                .Sum(t => t.Amount);

            decimal m2Expense = secondMonthTransactions
                .Where(t => t.Category != null && t.Category.Type == "Expense")
                .Sum(t => t.Amount);

            decimal m2Income = secondMonthTransactions
                .Where(t => t.Category != null && t.Category.Type == "Income")
                .Sum(t => t.Amount);

            var allCategories = firstMonthTransactions
                .Concat(secondMonthTransactions)
                .Where(t => t.Category != null && t.Category.Type == "Expense")
                .Select(t => t.Category!)
                .GroupBy(c => c.CategoryId)
                .Select(g => g.First())
                .ToList();

            List<CategoryComparisonItem> comparisonItems = allCategories
                .Select(category =>
                {
                    decimal amount1 = firstMonthTransactions
                        .Where(t => t.CategoryId == category.CategoryId && t.Category?.Type == "Expense")
                        .Sum(t => t.Amount);

                    decimal amount2 = secondMonthTransactions
                        .Where(t => t.CategoryId == category.CategoryId && t.Category?.Type == "Expense")
                        .Sum(t => t.Amount);

                    return new CategoryComparisonItem
                    {
                        CategoryName = category.Title,
                        CategoryIcon = category.Icon,
                        Month1Amount = amount1,
                        Month2Amount = amount2,
                        Difference = amount2 - amount1
                    };
                })
                .OrderByDescending(item => item.Month2Amount)
                .ThenByDescending(item => item.Month1Amount)
                .ToList();

            ViewBag.Month1Value = firstMonthDate.ToString("yyyy-MM");
            ViewBag.Month2Value = secondMonthDate.ToString("yyyy-MM");
            ViewBag.Month1Label = firstMonthDate.ToString("MMMM yyyy", culture);
            ViewBag.Month2Label = secondMonthDate.ToString("MMMM yyyy", culture);
            ViewBag.M1Expense = m1Expense;
            ViewBag.M1Income = m1Income;
            ViewBag.M2Expense = m2Expense;
            ViewBag.M2Income = m2Income;
            ViewBag.ExpenseDiff = m2Expense - m1Expense;
            ViewBag.ComparisonData = comparisonItems;

            return View(comparisonItems);
        }

        private static DateTime ParseMonthOrDefault(string? monthInput, DateTime fallback)
        {
            if (!string.IsNullOrWhiteSpace(monthInput) &&
                DateTime.TryParseExact(monthInput + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed))
            {
                return parsed;
            }

            return fallback;
        }
    }

    public class CategoryComparisonItem
    {
        public string CategoryName { get; set; } = string.Empty;
        public string CategoryIcon { get; set; } = string.Empty;
        public decimal Month1Amount { get; set; }
        public decimal Month2Amount { get; set; }
        public decimal Difference { get; set; }
    }
}