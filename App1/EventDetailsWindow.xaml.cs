using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;

namespace App1
{
    public partial class EventDetailsWindow : Window
    {
        private readonly int _eventId;

        private class ActivityInfo
        {
            public string Name { get; set; }
            public DateTime StartDateTime { get; set; }
            public int DurationMinutes { get; set; }
        }

        public EventDetailsWindow(int eventId)
        {
            InitializeComponent();
            _eventId = eventId;
            LoadData();
        }

        private void LoadData()
        {
            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var item = context.Event
                        .Include(e => e.Direction)
                        .Include(e => e.City)
                        .Include(e => e.Organizer.Account.Person)
                        .Include(e => e.Activity)
                        .FirstOrDefault(e => e.EventId == _eventId);

                    if (item == null)
                    {
                        UiHelper.ShowError("Мероприятие не найдено.");
                        Close();
                        return;
                    }

                    var viewModel = new EventListItem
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
                        Description = string.IsNullOrWhiteSpace(item.Description) ? "Описание не указано." : item.Description
                    };

                    DataContext = viewModel;

                    var activities = item.Activity
                        .OrderBy(a => a.StartDateTime)
                        .Select(a => new ActivityInfo
                        {
                            Name = a.Name,
                            StartDateTime = a.StartDateTime,
                            DurationMinutes = a.DurationMinutes
                        })
                        .ToList();

                    ActivitiesGrid.ItemsSource = activities;
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить данные мероприятия. " + ex.Message);
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
