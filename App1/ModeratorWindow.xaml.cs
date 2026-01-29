using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace App1
{
    public partial class ModeratorWindow : Window
    {
        private class ModeratorActivityItem
        {
            public int EventId { get; set; }
            public string ActivityName { get; set; }
            public string EventName { get; set; }
            public DateTime StartDateTime { get; set; }
            public string DirectionName { get; set; }
        }

        private readonly List<ModeratorActivityItem> _items = new List<ModeratorActivityItem>();

        public ModeratorWindow()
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
                ModeratorNameTextBlock.Text = UiHelper.GetNameWithPatronymic(AppSession.CurrentPerson?.FullName);
                LoadAvatar();

                using (var context = new UP02_ConferenceEntities())
                {
                    var moderatorId = AppSession.CurrentAccount.AccountId;
                    var moderator = context.Moderator
                        .Include("Account.Person")
                        .Include("Activity.Event.Direction")
                        .FirstOrDefault(m => m.ModeratorId == moderatorId);

                    _items.Clear();
                    if (moderator != null)
                    {
                        _items.AddRange(moderator.Activity
                            .Select(a => new ModeratorActivityItem
                            {
                                EventId = a.EventId,
                                ActivityName = a.Name,
                                EventName = a.Event != null ? a.Event.Name : "Не указано",
                                StartDateTime = a.StartDateTime,
                                DirectionName = a.Event != null && a.Event.Direction != null
                                    ? a.Event.Direction.Name
                                    : "Без направления"
                            })
                            .OrderBy(a => a.StartDateTime));

                        if (string.IsNullOrWhiteSpace(ModeratorNameTextBlock.Text))
                        {
                            ModeratorNameTextBlock.Text = UiHelper.GetNameWithPatronymic(moderator.Account?.Person?.FullName);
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
                UiHelper.ShowError("Не удалось загрузить активности модератора. " + ex.Message);
            }
        }

        private void LogoutButton_Click(object sender, RoutedEventArgs e)
        {
            AppSession.Clear();
            var window = new MainWindow();
            window.Show();
            Close();
        }

        private void ProfileButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new ModeratorProfileWindow();
            window.Show();
            Close();
        }

        private void SelectActivityButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new ModeratorActivitiesWindow();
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

        private void UpdateMetrics(List<ModeratorActivityItem> items)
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
            var selected = ActivitiesList.SelectedItem as ModeratorActivityItem;
            UpdateDetails(selected);
        }

        private void UpdateDetails(ModeratorActivityItem selected)
        {
            if (selected == null)
            {
                SelectedActivityTextBlock.Text = "Активность не выбрана";
                SelectedEventTextBox.Text = string.Empty;
                SelectedDateTextBox.Text = string.Empty;
                SelectedDirectionTextBox.Text = string.Empty;
                DetailsEmptyTextBlock.Visibility = Visibility.Visible;
                return;
            }

            SelectedActivityTextBlock.Text = selected.ActivityName;
            SelectedEventTextBox.Text = selected.EventName;
            SelectedDateTextBox.Text = selected.StartDateTime.ToString("dd.MM.yyyy HH:mm");
            SelectedDirectionTextBox.Text = selected.DirectionName;
            DetailsEmptyTextBlock.Visibility = Visibility.Collapsed;
        }

        private void DetailsButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var item = button?.Tag as ModeratorActivityItem;
            if (item == null)
            {
                return;
            }

            var window = new EventDetailsWindow(item.EventId);
            window.ShowDialog();
        }
    }
}
