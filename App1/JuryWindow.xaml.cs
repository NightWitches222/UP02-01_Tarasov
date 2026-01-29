using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace App1
{
    public partial class JuryWindow : Window
    {
        private class JuryActivityItem
        {
            public int ActivityId { get; set; }
            public int EventId { get; set; }
            public string ActivityName { get; set; }
            public string EventName { get; set; }
            public DateTime StartDateTime { get; set; }
            public string DirectionName { get; set; }
        }

        private class JuryParticipantItem
        {
            public int ParticipantId { get; set; }
            public int ActivityId { get; set; }
            public string FullName { get; set; }
            public int? Score { get; set; }
        }

        private readonly List<JuryActivityItem> _items = new List<JuryActivityItem>();
        private readonly List<JuryParticipantItem> _participants = new List<JuryParticipantItem>();

        public JuryWindow()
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
                JuryNameTextBlock.Text = UiHelper.GetNameWithPatronymic(AppSession.CurrentPerson?.FullName);
                LoadAvatar();

                using (var context = new UP02_ConferenceEntities())
                {
                    var juryId = AppSession.CurrentAccount.AccountId;
                    var jury = context.JuryMember
                        .Include("Account.Person")
                        .Include("Activity.Event.Direction")
                        .FirstOrDefault(j => j.JuryId == juryId);

                    _items.Clear();
                    if (jury != null)
                    {
                        _items.AddRange(jury.Activity
                            .Select(a => new JuryActivityItem
                            {
                                ActivityId = a.ActivityId,
                                EventId = a.EventId,
                                ActivityName = a.Name,
                                EventName = a.Event != null ? a.Event.Name : "Не указано",
                                StartDateTime = a.StartDateTime,
                                DirectionName = a.Event != null && a.Event.Direction != null
                                    ? a.Event.Direction.Name
                                    : "Без направления"
                            })
                            .OrderBy(a => a.StartDateTime));

                        if (string.IsNullOrWhiteSpace(JuryNameTextBlock.Text))
                        {
                            JuryNameTextBlock.Text = UiHelper.GetNameWithPatronymic(jury.Account?.Person?.FullName);
                        }
                    }

                    ActivitiesList.ItemsSource = _items;
                    UpdateMetrics(_items);

                    if (_items.Count > 0)
                    {
                        ActivitiesList.SelectedIndex = 0;
                    }
                    else
                    {
                        UpdateDetails(null);
                    }
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить активности жюри. " + ex.Message);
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

        private void UpdateMetrics(List<JuryActivityItem> items)
        {
            TotalActivitiesText.Text = $"Активностей: {items.Count}";

            var upcoming = items
                .Where(i => i.StartDateTime >= DateTime.Now)
                .OrderBy(i => i.StartDateTime)
                .FirstOrDefault();

            UpcomingText.Text = upcoming == null
                ? "Ближайшая: —"
                : $"Ближайшая: {upcoming.StartDateTime:dd.MM HH:mm}";
        }

        private void ActivitiesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = ActivitiesList.SelectedItem as JuryActivityItem;
            UpdateDetails(selected);
        }

        private void UpdateDetails(JuryActivityItem selected)
        {
            if (selected == null)
            {
                SelectedActivityTextBlock.Text = "Активность не выбрана";
                SelectedEventTextBox.Text = string.Empty;
                SelectedDateTextBox.Text = string.Empty;
                SelectedDirectionTextBox.Text = string.Empty;
                DetailsEmptyTextBlock.Visibility = Visibility.Visible;
                ParticipantsGrid.ItemsSource = null;
                ParticipantsEmptyTextBlock.Visibility = Visibility.Visible;
                SaveScoresButton.IsEnabled = false;
                return;
            }

            SelectedActivityTextBlock.Text = selected.ActivityName;
            SelectedEventTextBox.Text = selected.EventName;
            SelectedDateTextBox.Text = selected.StartDateTime.ToString("dd.MM.yyyy HH:mm");
            SelectedDirectionTextBox.Text = selected.DirectionName;
            DetailsEmptyTextBlock.Visibility = Visibility.Collapsed;
            LoadParticipants(selected.ActivityId);
        }

        private void DetailsButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var item = button?.Tag as JuryActivityItem;
            if (item == null)
            {
                return;
            }

            var window = new EventDetailsWindow(item.EventId);
            window.ShowDialog();
        }

        private void ProfileButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new JuryProfileWindow();
            window.Show();
            Close();
        }

        private void LoadParticipants(int activityId)
        {
            _participants.Clear();

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var items = context.ActivityParticipant
                        .Include(ap => ap.Participant.Account.Person)
                        .Where(ap => ap.ActivityId == activityId)
                        .Select(ap => new JuryParticipantItem
                        {
                            ActivityId = ap.ActivityId,
                            ParticipantId = ap.ParticipantId,
                            FullName = ap.Participant.Account.Person.FullName,
                            Score = ap.Score
                        })
                        .OrderBy(p => p.FullName)
                        .ToList();

                    _participants.AddRange(items);
                }
            }
            catch
            {
                _participants.Clear();
            }

            ParticipantsGrid.ItemsSource = _participants;
            ParticipantsEmptyTextBlock.Visibility = _participants.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SaveScoresButton.IsEnabled = _participants.Count > 0;
        }

        private void SaveScoresButton_Click(object sender, RoutedEventArgs e)
        {
            if (_participants.Count == 0)
            {
                return;
            }

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    foreach (var participant in _participants)
                    {
                        var entity = context.ActivityParticipant
                            .FirstOrDefault(ap => ap.ActivityId == participant.ActivityId
                                                  && ap.ParticipantId == participant.ParticipantId);
                        if (entity == null)
                        {
                            continue;
                        }

                        entity.Score = participant.Score;
                    }

                    context.SaveChanges();
                }

                UiHelper.ShowInfo("Оценки сохранены.");
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось сохранить оценки. " + ex.Message);
            }
        }
    }
}
