using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace App1
{
    public partial class ParticipantWindow : Window
    {
        private class ParticipantActivityItem
        {
            public string ActivityName { get; set; }
            public string EventName { get; set; }
            public int EventId { get; set; }
            public int ActivityId { get; set; }
            public DateTime StartDateTime { get; set; }
            public int? Score { get; set; }
        }

        private class GroupMemberItem
        {
            public string FullName { get; set; }
            public string Initials { get; set; }
            public int? Score { get; set; }
            public bool IsCurrent { get; set; }
        }

        private const string AllEventsLabel = "Все мероприятия";
        private readonly List<ParticipantActivityItem> _allItems = new List<ParticipantActivityItem>();

        public ParticipantWindow()
        {
            InitializeComponent();
            LoadData();
        }

        private void LoadData()
        {
            if (AppSession.CurrentAccount == null)
            {
                UiHelper.ShowWarning("Сессия истекла. Войдите снова.");
                var window = new MainWindow();
                window.Show();
                Close();
                return;
            }

            try
            {
                ParticipantNameTextBlock.Text = UiHelper.GetNameWithPatronymic(AppSession.CurrentPerson?.FullName);
                LoadAvatar();

                using (var context = new UP02_ConferenceEntities())
                {
                    var participantId = AppSession.CurrentAccount.AccountId;
                    var items = context.ActivityParticipant
                        .Include(ap => ap.Activity.Event)
                        .Where(ap => ap.ParticipantId == participantId)
                        .Select(ap => new ParticipantActivityItem
                        {
                            ActivityName = ap.Activity.Name,
                            EventName = ap.Activity.Event.Name,
                            EventId = ap.Activity.Event.EventId,
                            ActivityId = ap.Activity.ActivityId,
                            StartDateTime = ap.Activity.StartDateTime,
                            Score = ap.Score
                        })
                        .ToList();

                    _allItems.Clear();
                    _allItems.AddRange(items);

                    var eventNames = new List<string> { AllEventsLabel };
                    eventNames.AddRange(items.Select(i => i.EventName)
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                        .Distinct()
                        .OrderBy(n => n));
                    EventFilterComboBox.ItemsSource = eventNames;
                    EventFilterComboBox.SelectedIndex = 0;

                    SortComboBox.SelectedIndex = 0;
                    ApplyFilters();
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить активности участника. " + ex.Message);
            }
        }

        private void LogoutButton_Click(object sender, RoutedEventArgs e)
        {
            AppSession.Clear();
            var window = new MainWindow();
            window.Show();
            Close();
        }

        private void LoadAvatar()
        {
            AvatarImage.Source = UiHelper.GetPlaceholderAvatar();
            var path = UiHelper.ResolvePath(AppSession.CurrentPerson?.PhotoPath);
            if (!string.IsNullOrWhiteSpace(path) && Uri.TryCreate(path, UriKind.Absolute, out var uri))
            {
                try
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.UriSource = uri;
                    image.EndInit();
                    AvatarImage.Source = image;
                }
                catch
                {
                    AvatarImage.Source = UiHelper.GetPlaceholderAvatar();
                }
            }
        }

        private void ApplyFilters()
        {
            IEnumerable<ParticipantActivityItem> query = _allItems;

            var search = SearchTextBox.Text?.Trim();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(i =>
                    (!string.IsNullOrWhiteSpace(i.ActivityName) && i.ActivityName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrWhiteSpace(i.EventName) && i.EventName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            var selectedEvent = EventFilterComboBox.SelectedItem as string;
            if (!string.IsNullOrWhiteSpace(selectedEvent) && selectedEvent != AllEventsLabel)
            {
                query = query.Where(i => string.Equals(i.EventName, selectedEvent, StringComparison.OrdinalIgnoreCase));
            }

            if (StartDateFilterPicker.SelectedDate.HasValue)
            {
                var start = StartDateFilterPicker.SelectedDate.Value.Date;
                query = query.Where(i => i.StartDateTime.Date >= start);
            }

            if (EndDateFilterPicker.SelectedDate.HasValue)
            {
                var end = EndDateFilterPicker.SelectedDate.Value.Date;
                query = query.Where(i => i.StartDateTime.Date <= end);
            }

            var sortTag = (SortComboBox.SelectedItem as ComboBoxItem)?.Tag as string;
            switch (sortTag)
            {
                case "StartDesc":
                    query = query.OrderByDescending(i => i.StartDateTime);
                    break;
                case "ScoreAsc":
                    query = query.OrderBy(i => i.Score.HasValue ? 0 : 1).ThenBy(i => i.Score);
                    break;
                case "ScoreDesc":
                    query = query.OrderBy(i => i.Score.HasValue ? 0 : 1).ThenByDescending(i => i.Score);
                    break;
                default:
                    query = query.OrderBy(i => i.StartDateTime);
                    break;
            }

            var list = query.ToList();
            ActivitiesList.ItemsSource = list;
            UpdateMetrics(list);

            if (list.Count > 0)
            {
                ActivitiesList.SelectedItem = list[0];
                UpdateGroupMembers(list[0]);
                return;
            }

            UpdateGroupMembers(null);
        }

        private void UpdateMetrics(List<ParticipantActivityItem> items)
        {
            TotalActivitiesText.Text = $"Активностей: {items.Count}";
            var scored = items.Where(i => i.Score.HasValue).Select(i => i.Score.Value).ToList();
            if (scored.Count == 0)
            {
                AverageScoreText.Text = "Средняя оценка: —";
                return;
            }

            AverageScoreText.Text = $"Средняя оценка: {scored.Average():0.0}";
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded)
            {
                return;
            }

            ApplyFilters();
        }

        private void ResetFiltersButton_Click(object sender, RoutedEventArgs e)
        {
            SearchTextBox.Text = string.Empty;
            EventFilterComboBox.SelectedIndex = 0;
            StartDateFilterPicker.SelectedDate = null;
            EndDateFilterPicker.SelectedDate = null;
            SortComboBox.SelectedIndex = 0;
            ApplyFilters();
        }

        private void ActivitiesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = ActivitiesList.SelectedItem as ParticipantActivityItem;
            UpdateGroupMembers(selected);
        }

        private void UpdateGroupMembers(ParticipantActivityItem selected)
        {
            if (selected == null)
            {
                GroupActivityNameTextBlock.Text = "Выберите активность";
                GroupMembersList.ItemsSource = null;
                GroupEmptyTextBlock.Visibility = Visibility.Visible;
                return;
            }

            GroupActivityNameTextBlock.Text = selected.ActivityName;

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var currentParticipantId = AppSession.CurrentAccount.AccountId;
                    var items = context.ActivityParticipant
                        .Include(ap => ap.Participant.Account.Person)
                        .Where(ap => ap.ActivityId == selected.ActivityId)
                        .Select(ap => new GroupMemberItem
                        {
                            FullName = ap.Participant.Account.Person.FullName,
                            Score = ap.Score,
                            IsCurrent = ap.ParticipantId == currentParticipantId
                        })
                        .ToList();

                    foreach (var item in items)
                    {
                        item.Initials = GetInitials(item.FullName);
                    }

                    GroupMembersList.ItemsSource = items;
                    GroupEmptyTextBlock.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                }
            }
            catch
            {
                GroupMembersList.ItemsSource = null;
                GroupEmptyTextBlock.Visibility = Visibility.Visible;
            }
        }

        private void OpenEventButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.Tag == null)
            {
                return;
            }

            if (button.Tag is int eventId || int.TryParse(button.Tag.ToString(), out eventId))
            {
                var window = new EventDetailsWindow(eventId);
                window.ShowDialog();
            }
        }

        private void ProfileButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new ParticipantProfileWindow();
            window.Show();
            Close();
        }

        private void EventsButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new EventsWindow();
            window.Show();
            Close();
        }

        private static string GetInitials(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return "—";
            }

            var parts = fullName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                return $"{parts[0][0]}{parts[1][0]}".ToUpper();
            }

            return parts[0].Substring(0, 1).ToUpper();
        }
    }
}
