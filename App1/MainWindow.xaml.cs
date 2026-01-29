using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace App1
{
    public partial class MainWindow : Window
    {
        private class ActivityChartItem
        {
            public string Label { get; set; }
            public int Count { get; set; }
            public double BarHeight { get; set; }
            public bool IsToday { get; set; }
            public bool IsMax { get; set; }
            public string Tooltip { get; set; }
        }

        private readonly List<string> _tips = new List<string>
        {
            "Гость: быстрый просмотр мероприятий без входа.",
            "Доступ к расписанию и активностям в один клик.",
            "Удобный поиск по направлениям и датам.",
            "Следите за активностями и событиями в системе."
        };

        private int _tipIndex;
        private DispatcherTimer _tipTimer;

        public MainWindow()
        {
            InitializeComponent();
            LoadActivityChart();
            StartTipRotation();
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            var idNumber = IdNumberTextBox.Text?.Trim();
            var password = ShowPasswordCheckBox.IsChecked == true ? PasswordTextBox.Text : PasswordBox.Password;

            if (string.IsNullOrWhiteSpace(idNumber) || string.IsNullOrWhiteSpace(password))
            {
                UiHelper.ShowWarning("Введите IdNumber и пароль.");
                return;
            }

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var account = context.Account
                        .Include(a => a.Person)
                        .Include(a => a.Role)
                        .FirstOrDefault(a => a.IdNumber == idNumber && a.Password == password);

                    if (account == null)
                    {
                        UiHelper.ShowError("Неверные учетные данные. Проверьте IdNumber и пароль.");
                        return;
                    }

                    AppSession.CurrentAccount = account;
                    AppSession.CurrentPerson = account.Person;
                    AppSession.IsGuest = false;

                    OpenByRole(account.Role);
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось выполнить вход. " + ex.Message);
            }
        }

        private void GuestButton_Click(object sender, RoutedEventArgs e)
        {
            AppSession.Clear();
            AppSession.IsGuest = true;
            var window = new EventsWindow();
            window.Show();
            Close();
        }

        private void OpenByRole(Role role)
        {
            if (role == null)
            {
                UiHelper.ShowError("Не удалось определить роль пользователя.");
                return;
            }

            Window window;
            switch (role.RoleId)
            {
                case 1:
                    window = new OrganizerWindow();
                    break;
                case 2:
                    window = new ParticipantWindow();
                    break;
                case 3:
                    window = new ModeratorWindow();
                    break;
                case 4:
                    window = new JuryWindow();
                    break;
                default:
                    UiHelper.ShowError("Неизвестная роль пользователя.");
                    return;
            }

            window.Show();
            Close();
        }

        private void ShowPasswordCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            TogglePasswordVisibility();
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (PasswordTextBox.Visibility == Visibility.Visible)
            {
                PasswordTextBox.Text = PasswordBox.Password;
            }
        }

        private void TogglePasswordVisibility()
        {
            if (ShowPasswordCheckBox.IsChecked == true)
            {
                PasswordTextBox.Text = PasswordBox.Password;
                PasswordTextBox.Visibility = Visibility.Visible;
                PasswordBox.Visibility = Visibility.Collapsed;
                return;
            }

            PasswordBox.Password = PasswordTextBox.Text;
            PasswordBox.Visibility = Visibility.Visible;
            PasswordTextBox.Visibility = Visibility.Collapsed;
        }

        private void StartTipRotation()
        {
            
        }

        private void LoadActivityChart()
        {
            if (ActivityChartItemsControl == null)
            {
                return;
            }

            var items = new List<ActivityChartItem>();
            var today = DateTime.Today;
            var startDate = today.AddDays(-6);
            var countsByDate = new Dictionary<DateTime, int>();

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var data = context.Activity
                        .Where(a => DbFunctions.TruncateTime(a.StartDateTime) >= startDate)
                        .GroupBy(a => DbFunctions.TruncateTime(a.StartDateTime))
                        .Select(g => new { Date = g.Key, Count = g.Count() })
                        .ToList();

                    foreach (var item in data)
                    {
                        if (item.Date.HasValue)
                        {
                            countsByDate[item.Date.Value.Date] = item.Count;
                        }
                    }
                }
            }
            catch
            {
                countsByDate.Clear();
            }

            for (var i = 0; i < 7; i++)
            {
                var date = startDate.AddDays(i);
                countsByDate.TryGetValue(date, out var count);
                items.Add(new ActivityChartItem
                {
                    Label = date.ToString("dd.MM"),
                    Count = count,
                    IsToday = date.Date == today
                });
            }

            var maxValue = items.Max(i => i.Count);
            var scaleMax = Math.Max(1, maxValue);
            const double maxHeight = 88;
            const double minHeight = 12;
            var total = items.Sum(i => i.Count);
            var average = total / 7d;

            foreach (var item in items)
            {
                if (item.Count == 0)
                {
                    item.BarHeight = 6;
                }
                else
                {
                    item.BarHeight = minHeight + (maxHeight - minHeight) * item.Count / scaleMax;
                }

                item.IsMax = maxValue > 0 && item.Count == maxValue;
                item.Tooltip = $"{item.Label}: {item.Count} активностей";
            }

            ActivityChartItemsControl.ItemsSource = items;

            if (ChartTotalText != null)
            {
                ChartTotalText.Text = $"Всего: {total}";
            }

            if (ChartAverageText != null)
            {
                ChartAverageText.Text = $"Среднее: {average:0.0}";
            }

            if (ChartPeakText != null)
            {
                ChartPeakText.Text = $"Пик: {maxValue}";
            }

            if (ChartMaxValueText != null)
            {
                ChartMaxValueText.Text = maxValue.ToString();
            }

            if (ChartMidValueText != null)
            {
                var midValue = maxValue == 0 ? 0 : (int)Math.Round(maxValue / 2d);
                ChartMidValueText.Text = midValue.ToString();
            }

            if (ChartUpdatedText != null)
            {
                ChartUpdatedText.Text = $"Обновлено: {DateTime.Now:dd.MM.yyyy HH:mm}";
            }
        }
    }
}
