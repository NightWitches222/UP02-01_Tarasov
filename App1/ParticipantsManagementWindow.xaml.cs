using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace App1
{
    public partial class ParticipantsManagementWindow : Window
    {
        private class EventFilterItem
        {
            public int? EventId { get; set; }
            public string Name { get; set; }
        }

        private class ParticipantSummaryItem
        {
            public int ParticipantId { get; set; }
            public string FullName { get; set; }
            public string Email { get; set; }
            public int ActivitiesCount { get; set; }
            public double? AverageScore { get; set; }
            public List<int> EventIds { get; set; }
            public string ActivitiesLabel => $"Активностей: {ActivitiesCount}";
            public string AverageScoreLabel => AverageScore.HasValue ? $"Средняя: {AverageScore:0.0}" : "Средняя: —";
        }

        private class ParticipantActivityItem
        {
            public int ParticipantId { get; set; }
            public int ActivityId { get; set; }
            public string EventName { get; set; }
            public string ActivityName { get; set; }
            public string ScoreLabel { get; set; }
        }

        private readonly List<ParticipantSummaryItem> _allParticipants = new List<ParticipantSummaryItem>();

        public ParticipantsManagementWindow()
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

                    var participantBase = context.Participant
                        .Include(p => p.Account.Person)
                        .ToList();

                    var activityMap = context.ActivityParticipant
                        .Include(ap => ap.Activity)
                        .ToList()
                        .GroupBy(ap => ap.ParticipantId)
                        .ToDictionary(g => g.Key, g => g.ToList());

                    _allParticipants.Clear();
                    foreach (var participant in participantBase)
                    {
                        var person = participant.Account?.Person;
                        var activities = activityMap.ContainsKey(participant.ParticipantId)
                            ? activityMap[participant.ParticipantId]
                            : new List<ActivityParticipant>();

                        var scores = activities.Where(a => a.Score.HasValue).Select(a => a.Score.Value).ToList();
                        var average = scores.Count > 0 ? (double?)scores.Average() : null;

                        _allParticipants.Add(new ParticipantSummaryItem
                        {
                            ParticipantId = participant.ParticipantId,
                            FullName = person?.FullName ?? "Не указано",
                            Email = person?.Email ?? string.Empty,
                            ActivitiesCount = activities.Count,
                            AverageScore = average,
                            EventIds = activities.Select(a => a.Activity.EventId).Distinct().ToList()
                        });
                    }
                }

                ApplyFilters();
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить участников. " + ex.Message);
            }
        }

        private void ApplyFilters()
        {
            IEnumerable<ParticipantSummaryItem> query = _allParticipants;

            var search = SearchTextBox.Text?.Trim();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(p => !string.IsNullOrWhiteSpace(p.FullName)
                                         && p.FullName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            var eventFilter = EventFilterComboBox.SelectedItem as EventFilterItem;
            if (eventFilter != null && eventFilter.EventId.HasValue)
            {
                query = query.Where(p => p.EventIds.Contains(eventFilter.EventId.Value));
            }

            var list = query.OrderBy(p => p.FullName).ToList();
            ParticipantsList.ItemsSource = list;

            if (list.Count > 0)
            {
                ParticipantsList.SelectedIndex = 0;
            }
            else
            {
                UpdateParticipantDetails(null);
            }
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
            ApplyFilters();
        }

        private void ParticipantsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = ParticipantsList.SelectedItem as ParticipantSummaryItem;
            UpdateParticipantDetails(selected);
        }

        private void UpdateParticipantDetails(ParticipantSummaryItem selected)
        {
            if (selected == null)
            {
                SelectedParticipantTextBlock.Text = "Участник не выбран";
                ParticipantActivitiesGrid.ItemsSource = null;
                ActivitiesEmptyTextBlock.Text = "Выберите участника.";
                return;
            }

            SelectedParticipantTextBlock.Text = selected.FullName;
            LoadParticipantActivities(selected.ParticipantId);
        }

        private void LoadParticipantActivities(int participantId)
        {
            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var items = context.ActivityParticipant
                        .Include(ap => ap.Activity.Event)
                        .Where(ap => ap.ParticipantId == participantId)
                        .OrderBy(ap => ap.Activity.StartDateTime)
                        .Select(ap => new ParticipantActivityItem
                        {
                            ParticipantId = ap.ParticipantId,
                            ActivityId = ap.ActivityId,
                            EventName = ap.Activity.Event != null ? ap.Activity.Event.Name : "Не указано",
                            ActivityName = ap.Activity.Name,
                            ScoreLabel = ap.Score.HasValue ? ap.Score.Value.ToString() : "—"
                        })
                        .ToList();

                    ParticipantActivitiesGrid.ItemsSource = items;
                    ActivitiesEmptyTextBlock.Text = items.Count == 0 ? "У участника нет активностей." : string.Empty;
                }
            }
            catch
            {
                ParticipantActivitiesGrid.ItemsSource = null;
                ActivitiesEmptyTextBlock.Text = "Не удалось загрузить активности.";
            }
        }

        private void RemoveParticipantActivity_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var item = button?.Tag as ParticipantActivityItem;
            if (item == null)
            {
                return;
            }

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var entity = context.ActivityParticipant
                        .FirstOrDefault(ap => ap.ParticipantId == item.ParticipantId
                                              && ap.ActivityId == item.ActivityId);
                    if (entity == null)
                    {
                        return;
                    }

                    context.ActivityParticipant.Remove(entity);
                    context.SaveChanges();
                }

                LoadData();
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось удалить участника из активности. " + ex.Message);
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
