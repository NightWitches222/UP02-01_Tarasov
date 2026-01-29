using System;
using System.Windows;
using System.Windows.Media.Imaging;

namespace App1
{
    public partial class OrganizerWindow : Window
    {
        public OrganizerWindow()
        {
            InitializeComponent();
            LoadProfile();
        }

        private void LoadProfile()
        {
            if (AppSession.CurrentPerson == null)
            {
                UiHelper.ShowWarning("Сессия истекла. Войдите снова.");
                var window = new MainWindow();
                window.Show();
                Close();
                return;
            }

            GreetingTextBlock.Text = UiHelper.GetGreeting(DateTime.Now);
            NameTextBlock.Text = UiHelper.GetNameWithPatronymic(AppSession.CurrentPerson.FullName);

            PhotoImage.Source = UiHelper.GetPlaceholderAvatar();
            var path = UiHelper.ResolvePath(AppSession.CurrentPerson.PhotoPath);
            if (!string.IsNullOrWhiteSpace(path) && Uri.TryCreate(path, UriKind.Absolute, out var uri))
            {
                try
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.UriSource = uri;
                    image.EndInit();
                    PhotoImage.Source = image;
                }
                catch
                {
                    PhotoImage.Source = UiHelper.GetPlaceholderAvatar();
                }
            }
        }

        private void ProfileButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new OrganizerProfileWindow();
            window.Show();
            Close();
        }

        private void EventsButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new EventsManagementWindow();
            window.Show();
            Close();
        }

        private void ActivitiesButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new ActivitiesWindow();
            window.Show();
            Close();
        }

        private void ParticipantsButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new ParticipantsManagementWindow();
            window.Show();
            Close();
        }

        private void LogoutButton_Click(object sender, RoutedEventArgs e)
        {
            AppSession.Clear();
            var window = new MainWindow();
            window.Show();
            Close();
        }
    }
}
