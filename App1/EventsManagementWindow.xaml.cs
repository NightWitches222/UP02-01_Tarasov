using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace App1
{
    public partial class EventsManagementWindow : Window
    {
        private readonly List<EventListItem> _allEvents = new List<EventListItem>();

        private class DirectionFilterItem
        {
            public int? DirectionId { get; set; }
            public string Name { get; set; }
        }

        public EventsManagementWindow()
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
                    var filterItems = new List<DirectionFilterItem>
                    {
                        new DirectionFilterItem { DirectionId = null, Name = "Все направления" }
                    };
                    filterItems.AddRange(context.Direction
                        .OrderBy(d => d.Name)
                        .Select(d => new DirectionFilterItem { DirectionId = d.DirectionId, Name = d.Name })
                        .ToList());
                    DirectionComboBox.ItemsSource = filterItems;
                    DirectionComboBox.SelectedIndex = 0;

                    var events = context.Event
                        .Include(e => e.Direction)
                        .Include(e => e.City)
                        .Include(e => e.Organizer.Account.Person)
                        .OrderBy(e => e.StartDate)
                        .ToList();

                    _allEvents.Clear();
                    foreach (var item in events)
                    {
                        _allEvents.Add(new EventListItem
                        {
                            EventId = item.EventId,
                            DirectionId = item.DirectionId,
                            Name = item.Name,
                            DirectionName = item.Direction != null ? item.Direction.Name : "Без направления",
                            StartDate = item.StartDate,
                            EndDate = item.EndDate,
                            CityName = item.City != null ? item.City.Name : "Не указан",
                            OrganizerName = item.Organizer != null && item.Organizer.Account != null
                                ? item.Organizer.Account.Person.FullName
                                : "Не указан",
                            LogoPath = item.LogoPath,
                            Description = item.Description
                        });
                    }
                }

                ApplyFilters();
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить мероприятия. " + ex.Message);
            }
        }

        private void ApplyFilters()
        {
            IEnumerable<EventListItem> query = _allEvents;

            var directionItem = DirectionComboBox.SelectedItem as DirectionFilterItem;
            if (directionItem != null && directionItem.DirectionId.HasValue)
            {
                query = query.Where(e => e.DirectionId == directionItem.DirectionId);
            }

            var selectedDate = DateFilterPicker.SelectedDate;
            if (selectedDate.HasValue)
            {
                var day = selectedDate.Value.Date;
                query = query.Where(e => e.StartDate.Date <= day && e.EndDate.Date >= day);
            }

            var search = SearchTextBox.Text?.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(e =>
                    (e.Name ?? string.Empty).ToLowerInvariant().Contains(search) ||
                    (e.DirectionName ?? string.Empty).ToLowerInvariant().Contains(search) ||
                    (e.CityName ?? string.Empty).ToLowerInvariant().Contains(search) ||
                    (e.OrganizerName ?? string.Empty).ToLowerInvariant().Contains(search));
            }

            EventsGrid.ItemsSource = query.ToList();
        }

        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilters();
        }

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilters();
        }

        private void ResetFiltersButton_Click(object sender, RoutedEventArgs e)
        {
            DirectionComboBox.SelectedIndex = 0;
            DateFilterPicker.SelectedDate = null;
            SearchTextBox.Text = string.Empty;
        }

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new EventEditWindow(null);
            if (window.ShowDialog() == true)
            {
                LoadData();
            }
        }

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var item = button?.Tag as EventListItem;
            if (item == null)
            {
                return;
            }

            var window = new EventEditWindow(item.EventId);
            if (window.ShowDialog() == true)
            {
                LoadData();
            }
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var item = button?.Tag as EventListItem;
            if (item == null)
            {
                return;
            }

            var result = MessageBox.Show("Удалить мероприятие без активности невозможно отменить. Продолжить?",
                "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var entity = context.Event
                        .Include(ev => ev.Activity)
                        .FirstOrDefault(ev => ev.EventId == item.EventId);

                    if (entity == null)
                    {
                        UiHelper.ShowError("Мероприятие не найдено.");
                        return;
                    }

                    if (entity.Activity.Any())
                    {
                        UiHelper.ShowWarning("Нельзя удалить мероприятие, в котором уже есть активности.");
                        return;
                    }

                    context.Event.Remove(entity);
                    context.SaveChanges();
                }

                LoadData();
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось удалить мероприятие. " + ex.Message);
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
