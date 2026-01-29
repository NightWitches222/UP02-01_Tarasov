using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace App1
{
    public partial class ActivityEditWindow : Window
    {
        public static bool IsOpen { get; private set; }

        private readonly int? _activityId;
        private readonly int? _preselectedEventId;
        private List<Event> _events = new List<Event>();
        private DateTime? _currentStartDateTime;
        private int? _originalEventId;

        public ActivityEditWindow(int? activityId, int? preselectedEventId = null)
        {
            InitializeComponent();
            _activityId = activityId;
            _preselectedEventId = preselectedEventId;

            IsOpen = true;
            Closed += (s, e) => { IsOpen = false; };

            LoadEvents();

            if (_activityId.HasValue)
            {
                TitleTextBlock.Text = "Редактирование активности";
                EventComboBox.IsEnabled = false;
                LoadActivity();
            }
            else
            {
                TitleTextBlock.Text = "Добавление активности";
                IdPanel.Visibility = Visibility.Collapsed;
                EventComboBox.IsEnabled = true;
                if (_preselectedEventId.HasValue)
                {
                    EventComboBox.SelectedItem = _events.FirstOrDefault(e => e.EventId == _preselectedEventId.Value);
                }
                UpdateTimeSlots();
            }
        }

        private void LoadEvents()
        {
            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    _events = context.Event.OrderBy(e => e.Name).ToList();
                }

                EventComboBox.ItemsSource = _events;
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить мероприятия. " + ex.Message);
            }
        }

        private void LoadActivity()
        {
            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var activity = context.Activity.FirstOrDefault(a => a.ActivityId == _activityId.Value);
                    if (activity == null)
                    {
                        UiHelper.ShowError("Активность не найдена.");
                        Close();
                        return;
                    }

                    IdTextBox.Text = activity.ActivityId.ToString();
                    NameTextBox.Text = activity.Name;
                    DescriptionTextBox.Text = activity.Description;
                    _currentStartDateTime = activity.StartDateTime;
                    _originalEventId = activity.EventId;

                    EventComboBox.SelectedItem = _events.FirstOrDefault(e => e.EventId == activity.EventId);
                    UpdateTimeSlots();

                    if (_currentStartDateTime.HasValue)
                    {
                        StartTimeComboBox.SelectedItem = _currentStartDateTime.Value;
                    }
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить активность. " + ex.Message);
            }
        }

        private void EventComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selectedEvent = EventComboBox.SelectedItem as Event;
            if (_activityId.HasValue && selectedEvent != null && _originalEventId.HasValue
                && selectedEvent.EventId != _originalEventId.Value)
            {
                _currentStartDateTime = null;
            }
            UpdateTimeSlots();
        }

        private void UpdateTimeSlots()
        {
            var selectedEvent = EventComboBox.SelectedItem as Event;
            if (selectedEvent == null)
            {
                StartTimeComboBox.ItemsSource = null;
                return;
            }

            var slots = BuildTimeSlots(selectedEvent.StartDate, selectedEvent.EndDate);

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var existing = context.Activity
                        .Where(a => a.EventId == selectedEvent.EventId)
                        .ToList();

                    if (_activityId.HasValue)
                    {
                        existing = existing.Where(a => a.ActivityId != _activityId.Value).ToList();
                    }

                    slots = slots
                        .Where(slot => IsSlotAvailable(slot, existing))
                        .ToList();
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось рассчитать слоты времени. " + ex.Message);
            }

            if (_currentStartDateTime.HasValue && !slots.Contains(_currentStartDateTime.Value))
            {
                slots.Add(_currentStartDateTime.Value);
            }

            slots = slots.OrderBy(s => s).ToList();
            StartTimeComboBox.ItemsSource = slots;

            if (_currentStartDateTime.HasValue)
            {
                StartTimeComboBox.SelectedItem = _currentStartDateTime.Value;
            }
        }

        private List<DateTime> BuildTimeSlots(DateTime startDate, DateTime endDate)
        {
            var slots = new List<DateTime>();
            if (endDate.Date < startDate.Date)
            {
                return slots;
            }

            for (var date = startDate.Date; date <= endDate.Date; date = date.AddDays(1))
            {
                var current = date.AddHours(9);
                var dayEnd = date.AddHours(18);
                while (current.AddMinutes(90) <= dayEnd)
                {
                    slots.Add(current);
                    current = current.AddMinutes(105);
                }
            }

            return slots;
        }

        private bool IsSlotAvailable(DateTime slotStart, List<Activity> existing)
        {
            var slotEnd = slotStart.AddMinutes(90);
            foreach (var activity in existing)
            {
                var blockStart = activity.StartDateTime.AddMinutes(-15);
                var blockEnd = activity.StartDateTime.AddMinutes(activity.DurationMinutes + 15);
                if (slotStart < blockEnd && slotEnd > blockStart)
                {
                    return false;
                }
            }

            return true;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var name = NameTextBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                UiHelper.ShowWarning("Название активности обязательно для заполнения.");
                return;
            }

            var selectedEvent = EventComboBox.SelectedItem as Event;
            if (selectedEvent == null)
            {
                UiHelper.ShowWarning("Выберите мероприятие.");
                return;
            }

            if (StartTimeComboBox.SelectedItem == null)
            {
                UiHelper.ShowWarning("Выберите время начала.");
                return;
            }

            var startDateTime = (DateTime)StartTimeComboBox.SelectedItem;

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    Activity entity;
                    if (_activityId.HasValue)
                    {
                        entity = context.Activity.FirstOrDefault(a => a.ActivityId == _activityId.Value);
                        if (entity == null)
                        {
                            UiHelper.ShowError("Активность не найдена.");
                            return;
                        }
                    }
                    else
                    {
                        var nextId = context.Activity.Any() ? context.Activity.Max(a => a.ActivityId) + 1 : 1;
                        entity = new Activity
                        {
                            ActivityId = nextId
                        };
                        context.Activity.Add(entity);
                    }

                    entity.Name = name;
                    entity.Description = DescriptionTextBox.Text?.Trim();
                    entity.EventId = selectedEvent.EventId;
                    entity.StartDateTime = startDateTime;
                    entity.DurationMinutes = 90;

                    context.SaveChanges();
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось сохранить активность. " + ex.Message);
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
