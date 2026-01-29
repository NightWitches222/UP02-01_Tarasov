using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace App1
{
    public partial class ActivitiesWindow : Window
    {
        private readonly List<ActivityListItem> _allActivities = new List<ActivityListItem>();

        public ActivitiesWindow()
        {
            InitializeComponent();
            LoadData();
        }

        private void LoadData()
        {
            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var events = context.Event.OrderBy(e => e.Name).ToList();
                    var allEventsItem = new Event
                    {
                        EventId = 0,
                        Name = "Все мероприятия",
                        StartDate = DateTime.Today,
                        EndDate = DateTime.Today,
                        CityId = events.Count > 0 ? events[0].CityId : 1
                    };
                    events.Insert(0, allEventsItem);
                    EventComboBox.ItemsSource = events;
                    EventComboBox.SelectedIndex = 0;

                    var activities = context.Activity
                        .Include(a => a.Event.Direction)
                        .Include(a => a.Event.City)
                        .OrderBy(a => a.StartDateTime)
                        .ToList();

                    _allActivities.Clear();
                    foreach (var item in activities)
                    {
                        _allActivities.Add(new ActivityListItem
                        {
                            ActivityId = item.ActivityId,
                            EventId = item.EventId,
                            Name = item.Name,
                            Description = item.Description,
                            StartDateTime = item.StartDateTime,
                            DurationMinutes = item.DurationMinutes,
                            EventName = item.Event != null ? item.Event.Name : "Не указано",
                            DirectionName = item.Event != null && item.Event.Direction != null
                                ? item.Event.Direction.Name
                                : "Без направления",
                            CityName = item.Event != null && item.Event.City != null ? item.Event.City.Name : "Не указан"
                        });
                    }
                }

                SortComboBox.SelectedIndex = 0;
                ApplyFilters();
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить активности. " + ex.Message);
            }
        }

        private void ApplyFilters()
        {
            IEnumerable<ActivityListItem> query = _allActivities;

            var selectedEvent = EventComboBox.SelectedItem as Event;
            if (selectedEvent != null && selectedEvent.EventId != 0)
            {
                query = query.Where(a => a.EventId == selectedEvent.EventId);
            }

            var search = SearchTextBox.Text?.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(a => GetSearchText(a).Contains(search));
            }

            if (SortComboBox.SelectedIndex == 1)
            {
                query = query.OrderByDescending(a => a.StartDateTime);
            }
            else
            {
                query = query.OrderBy(a => a.StartDateTime);
            }

            ActivitiesGrid.ItemsSource = query.ToList();
        }

        private string GetSearchText(ActivityListItem item)
        {
            var parts = new[]
            {
                item.Name,
                item.Description,
                item.EventName,
                item.DirectionName,
                item.CityName
            };

            return string.Join(" ", parts.Where(p => !string.IsNullOrWhiteSpace(p))).ToLowerInvariant();
        }

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilters();
        }

        private void EventComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilters();
        }

        private void SortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilters();
        }

        private void ResetFiltersButton_Click(object sender, RoutedEventArgs e)
        {
            SearchTextBox.Text = string.Empty;
            EventComboBox.SelectedIndex = 0;
            SortComboBox.SelectedIndex = 0;
        }

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            if (ActivityEditWindow.IsOpen)
            {
                UiHelper.ShowWarning("Окно редактирования активности уже открыто.");
                return;
            }

            var window = new ActivityEditWindow(null);
            if (window.ShowDialog() == true)
            {
                LoadData();
            }
        }

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            if (ActivityEditWindow.IsOpen)
            {
                UiHelper.ShowWarning("Окно редактирования активности уже открыто.");
                return;
            }

            var button = sender as Button;
            var item = button?.Tag as ActivityListItem;
            if (item == null)
            {
                return;
            }

            var window = new ActivityEditWindow(item.ActivityId);
            if (window.ShowDialog() == true)
            {
                LoadData();
            }
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var item = button?.Tag as ActivityListItem;
            if (item == null)
            {
                return;
            }

            var result = MessageBox.Show("Удалить активность невозможно отменить. Продолжить?",
                "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var activity = context.Activity
                        .Include(a => a.JuryMember)
                        .FirstOrDefault(a => a.ActivityId == item.ActivityId);

                    if (activity == null)
                    {
                        UiHelper.ShowError("Активность не найдена.");
                        return;
                    }

                    if (activity.JuryMember.Any())
                    {
                        UiHelper.ShowWarning("Активность с назначенным жюри удалить нельзя.");
                        return;
                    }

                    context.Activity.Remove(activity);
                    context.SaveChanges();
                }

                LoadData();
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось удалить активность. " + ex.Message);
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new OrganizerWindow();
            window.Show();
            Close();
        }
    }
}
