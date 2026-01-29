using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace App1
{
    public partial class ModeratorActivitiesWindow : Window
    {
        private class EventFilterItem
        {
            public int? EventId { get; set; }
            public string Name { get; set; }
        }

        private class DirectionFilterItem
        {
            public int? DirectionId { get; set; }
            public string Name { get; set; }
        }

        private class ModeratorActivityOption
        {
            public int ActivityId { get; set; }
            public int EventId { get; set; }
            public int? DirectionId { get; set; }
            public string ActivityName { get; set; }
            public string EventName { get; set; }
            public DateTime StartDateTime { get; set; }
            public string DirectionName { get; set; }
            public bool IsAssigned { get; set; }
            public string SelectButtonText => IsAssigned ? "Выбрано" : "Выбрать";
            public bool CanSelect => !IsAssigned;
        }

        private readonly List<ModeratorActivityOption> _allItems = new List<ModeratorActivityOption>();

        public ModeratorActivitiesWindow()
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
                using (var context = new UP02_ConferenceEntities())
                {
                    var eventFilters = new List<EventFilterItem>
                    {
                        new EventFilterItem { EventId = null, Name = "Все мероприятия" }
                    };
                    eventFilters.AddRange(context.Event
                        .OrderBy(e => e.Name)
                        .Select(e => new EventFilterItem { EventId = e.EventId, Name = e.Name })
                        .ToList());
                    EventFilterComboBox.ItemsSource = eventFilters;
                    EventFilterComboBox.SelectedIndex = 0;

                    var directionFilters = new List<DirectionFilterItem>
                    {
                        new DirectionFilterItem { DirectionId = null, Name = "Все направления" }
                    };
                    directionFilters.AddRange(context.Direction
                        .OrderBy(d => d.Name)
                        .Select(d => new DirectionFilterItem { DirectionId = d.DirectionId, Name = d.Name })
                        .ToList());
                    DirectionFilterComboBox.ItemsSource = directionFilters;
                    DirectionFilterComboBox.SelectedIndex = 0;

                    var moderator = GetOrCreateModerator(context, AppSession.CurrentAccount.AccountId);
                    var assigned = new HashSet<int>(moderator.Activity.Select(a => a.ActivityId));

                    var items = context.Activity
                        .Include(a => a.Event.Direction)
                        .OrderBy(a => a.StartDateTime)
                        .ToList();

                    _allItems.Clear();
                    foreach (var activity in items)
                    {
                        _allItems.Add(new ModeratorActivityOption
                        {
                            ActivityId = activity.ActivityId,
                            EventId = activity.EventId,
                            DirectionId = activity.Event?.DirectionId,
                            ActivityName = activity.Name,
                            EventName = activity.Event != null ? activity.Event.Name : "Не указано",
                            StartDateTime = activity.StartDateTime,
                            DirectionName = activity.Event != null && activity.Event.Direction != null
                                ? activity.Event.Direction.Name
                                : "Без направления",
                            IsAssigned = assigned.Contains(activity.ActivityId)
                        });
                    }

                    ApplyFilters();
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить активности. " + ex.Message);
            }
        }

        private static Moderator GetOrCreateModerator(UP02_ConferenceEntities context, int accountId)
        {
            var moderator = context.Moderator
                .Include(m => m.Activity)
                .FirstOrDefault(m => m.ModeratorId == accountId);

            if (moderator != null)
            {
                return moderator;
            }

            moderator = new Moderator { ModeratorId = accountId };
            context.Moderator.Add(moderator);
            context.SaveChanges();
            context.Entry(moderator).Collection(m => m.Activity).Load();
            return moderator;
        }

        private void ApplyFilters()
        {
            IEnumerable<ModeratorActivityOption> query = _allItems;

            var search = SearchTextBox.Text?.Trim();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(i =>
                    (!string.IsNullOrWhiteSpace(i.ActivityName) && i.ActivityName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrWhiteSpace(i.EventName) && i.EventName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            var eventFilter = EventFilterComboBox.SelectedItem as EventFilterItem;
            if (eventFilter != null && eventFilter.EventId.HasValue)
            {
                query = query.Where(i => i.EventId == eventFilter.EventId.Value);
            }

            var directionFilter = DirectionFilterComboBox.SelectedItem as DirectionFilterItem;
            if (directionFilter != null && directionFilter.DirectionId.HasValue)
            {
                query = query.Where(i => i.DirectionId == directionFilter.DirectionId.Value);
            }

            ActivitiesList.ItemsSource = query.ToList();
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
            DirectionFilterComboBox.SelectedIndex = 0;
            ApplyFilters();
        }

        private void SelectButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var item = button?.Tag as ModeratorActivityOption;
            if (item == null || item.IsAssigned)
            {
                return;
            }

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var moderator = GetOrCreateModerator(context, AppSession.CurrentAccount.AccountId);
                    var activity = context.Activity.FirstOrDefault(a => a.ActivityId == item.ActivityId);
                    if (activity == null)
                    {
                        UiHelper.ShowWarning("Активность не найдена.");
                        return;
                    }

                    context.Entry(moderator).Collection(m => m.Activity).Load();
                    if (moderator.Activity.Any(a => a.ActivityId == activity.ActivityId))
                    {
                        item.IsAssigned = true;
                        ActivitiesList.Items.Refresh();
                        return;
                    }

                    moderator.Activity.Add(activity);
                    context.SaveChanges();
                }

                item.IsAssigned = true;
                ActivitiesList.Items.Refresh();
                UiHelper.ShowInfo("Активность назначена для модерации.");
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось назначить активность. " + ex.Message);
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new ModeratorWindow();
            window.Show();
            Close();
        }
    }
}
