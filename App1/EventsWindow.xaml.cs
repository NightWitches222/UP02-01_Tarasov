using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace App1
{
    public partial class EventsWindow : Window
    {
        private readonly List<EventListItem> _allEvents = new List<EventListItem>();
        private bool _isParticipantView;
        private int? _participantId;

        private class DirectionFilterItem
        {
            public int? DirectionId { get; set; }
            public string Name { get; set; }
        }

        public EventsWindow()
        {
            InitializeComponent();
            Loaded += EventsWindow_Loaded;
            RootGrid.SizeChanged += RootGrid_SizeChanged;
            ConfigureHeader();
            LoadData();
        }

        private void ConfigureHeader()
        {
            _isParticipantView = AppSession.CurrentAccount != null
                                 && !AppSession.IsGuest
                                 && AppSession.CurrentAccount.RoleId == 2;
            _participantId = _isParticipantView ? AppSession.CurrentAccount.AccountId : (int?)null;

            if (HeaderActionButton == null)
            {
                return;
            }

            HeaderActionButton.Content = _isParticipantView ? "Назад" : "Вход";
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

                    var registeredEventIds = new HashSet<int>();
                    if (_isParticipantView && _participantId.HasValue)
                    {
                        var ids = context.ActivityParticipant
                            .Include(ap => ap.Activity)
                            .Where(ap => ap.ParticipantId == _participantId.Value)
                            .Select(ap => ap.Activity.EventId)
                            .Distinct()
                            .ToList();
                        registeredEventIds = new HashSet<int>(ids);
                    }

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
                            Description = item.Description,
                            IsRegistered = registeredEventIds.Contains(item.EventId),
                            IsParticipantView = _isParticipantView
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

            EventsListView.ItemsSource = query.ToList();
            UpdateListHeight();
        }

        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilters();
        }

        private void ResetFiltersButton_Click(object sender, RoutedEventArgs e)
        {
            DirectionComboBox.SelectedIndex = 0;
            DateFilterPicker.SelectedDate = null;
        }

        private void DetailsButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var item = button?.Tag as EventListItem;
            if (item == null)
            {
                return;
            }

            var window = new EventDetailsWindow(item.EventId);
            window.Show();
        }

        private void HeaderActionButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isParticipantView)
            {
                var window = new ParticipantWindow();
                window.Show();
                Close();
                return;
            }

            AppSession.Clear();
            var login = new MainWindow();
            login.Show();
            Close();
        }

        private void RegisterButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_isParticipantView || !_participantId.HasValue)
            {
                UiHelper.ShowWarning("Для записи войдите как участник.");
                return;
            }

            var button = sender as Button;
            var item = button?.Tag as EventListItem;
            if (item == null)
            {
                return;
            }

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var activityIds = context.Activity
                        .Where(a => a.EventId == item.EventId)
                        .Select(a => a.ActivityId)
                        .ToList();

                    if (activityIds.Count == 0)
                    {
                        UiHelper.ShowWarning("В мероприятии пока нет активностей для записи.");
                        return;
                    }

                    var existing = context.ActivityParticipant
                        .Where(ap => ap.ParticipantId == _participantId.Value && activityIds.Contains(ap.ActivityId))
                        .Select(ap => ap.ActivityId)
                        .ToList();

                    var existingSet = new HashSet<int>(existing);
                    var added = 0;
                    foreach (var activityId in activityIds)
                    {
                        if (existingSet.Contains(activityId))
                        {
                            continue;
                        }

                        context.ActivityParticipant.Add(new ActivityParticipant
                        {
                            ActivityId = activityId,
                            ParticipantId = _participantId.Value,
                            Score = null
                        });
                        added++;
                    }

                    if (added == 0)
                    {
                        UiHelper.ShowInfo("Вы уже записаны на это мероприятие.");
                        item.IsRegistered = true;
                        EventsListView.Items.Refresh();
                        return;
                    }

                    context.SaveChanges();
                    item.IsRegistered = true;
                    EventsListView.Items.Refresh();
                    UiHelper.ShowInfo("Вы записаны на мероприятие.");
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось записаться. " + ex.Message);
            }
        }

        private void EventsWindow_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateListHeight();
        }

        private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateListHeight();
        }

        private void UpdateListHeight()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (EventsListBorder == null || EventsListView == null)
                {
                    return;
                }

                var top = EventsListBorder.TranslatePoint(new Point(0, 0), RootGrid).Y;
                var available = RootGrid.ActualHeight - top;
                if (available < 0)
                {
                    available = 0;
                }

                var total = 0.0;
                var hasVirtualized = false;
                for (var i = 0; i < EventsListView.Items.Count; i++)
                {
                    var container = EventsListView.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement;
                    if (container == null)
                    {
                        hasVirtualized = true;
                        break;
                    }

                    total += container.ActualHeight + container.Margin.Top + container.Margin.Bottom;
                }

                if (hasVirtualized)
                {
                    EventsListBorder.Height = available;
                    return;
                }

                EventsListBorder.Height = Math.Min(total, available);
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }
}
