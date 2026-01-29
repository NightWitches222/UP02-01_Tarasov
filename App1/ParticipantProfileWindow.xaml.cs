using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace App1
{
    public partial class ParticipantProfileWindow : Window
    {
        private readonly int _accountId;
        private List<Country> _countries = new List<Country>();
        private bool _isCountryFilterUpdating;

        public ParticipantProfileWindow()
        {
            InitializeComponent();

            if (AppSession.CurrentAccount == null)
            {
                UiHelper.ShowWarning("Сессия истекла. Войдите снова.");
                var window = new MainWindow();
                window.Show();
                Close();
                return;
            }

            _accountId = AppSession.CurrentAccount.AccountId;
            LoadData();
        }

        private void LoadData()
        {
            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var account = context.Account
                        .Include(a => a.Person)
                        .FirstOrDefault(a => a.AccountId == _accountId);

                    if (account == null)
                    {
                        UiHelper.ShowError("Профиль не найден.");
                        Close();
                        return;
                    }

                    var genders = new List<string> { "мужской", "женский" };
                    if (!string.IsNullOrWhiteSpace(account.Person.Gender) && !genders.Contains(account.Person.Gender))
                    {
                        genders.Add(account.Person.Gender);
                    }

                    GenderComboBox.ItemsSource = genders;
                    GenderComboBox.SelectedItem = account.Person.Gender;

                    _countries = context.Country.OrderBy(c => c.NameRu).ToList();
                    CountryComboBox.ItemsSource = _countries;

                    IdNumberTextBox.Text = account.IdNumber;
                    FullNameTextBox.Text = account.Person.FullName;
                    EmailTextBox.Text = account.Person.Email;
                    PhoneTextBox.Text = account.Person.Phone;
                    BirthDatePicker.SelectedDate = account.Person.BirthDate;
                    PhotoPathTextBox.Text = account.Person.PhotoPath;
                    CountryComboBox.SelectedItem = account.Person.CountryId.HasValue
                        ? _countries.FirstOrDefault(c => c.CountryId == account.Person.CountryId.Value)
                        : null;

                    UpdatePhoto(account.Person.PhotoPath);
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить профиль. " + ex.Message);
            }
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var fullName = FullNameTextBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(fullName))
            {
                UiHelper.ShowWarning("ФИО обязательно для заполнения.");
                return;
            }

            var newPassword = ShowPasswordCheckBox.IsChecked == true ? NewPasswordTextBox.Text : NewPasswordBox.Password;
            var repeatPassword = ShowPasswordCheckBox.IsChecked == true ? RepeatPasswordTextBox.Text : RepeatPasswordBox.Password;

            if (!string.IsNullOrWhiteSpace(newPassword) || !string.IsNullOrWhiteSpace(repeatPassword))
            {
                if (string.IsNullOrWhiteSpace(newPassword) || string.IsNullOrWhiteSpace(repeatPassword))
                {
                    UiHelper.ShowWarning("Введите и подтвердите новый пароль.");
                    return;
                }

                if (!string.Equals(newPassword, repeatPassword, StringComparison.Ordinal))
                {
                    UiHelper.ShowError("Пароли не совпадают. Повторите ввод.");
                    return;
                }
            }

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var account = context.Account
                        .Include(a => a.Person)
                        .FirstOrDefault(a => a.AccountId == _accountId);

                    if (account == null)
                    {
                        UiHelper.ShowError("Профиль не найден.");
                        return;
                    }

                    account.Person.FullName = fullName;
                    account.Person.Gender = GenderComboBox.SelectedItem as string;
                    account.Person.Email = EmailTextBox.Text?.Trim();
                    account.Person.Phone = PhoneTextBox.Text?.Trim();
                    account.Person.BirthDate = BirthDatePicker.SelectedDate;

                    var country = CountryComboBox.SelectedItem as Country;
                    if (country == null && !string.IsNullOrWhiteSpace(CountryComboBox.Text))
                    {
                        country = _countries.FirstOrDefault(c => string.Equals(c.NameRu, CountryComboBox.Text.Trim(),
                            StringComparison.OrdinalIgnoreCase));
                        if (country != null)
                        {
                            CountryComboBox.SelectedItem = country;
                        }
                    }

                    account.Person.CountryId = country?.CountryId;
                    account.Person.PhotoPath = PhotoPathTextBox.Text?.Trim();

                    if (!string.IsNullOrWhiteSpace(newPassword))
                    {
                        account.Password = newPassword;
                    }

                    context.SaveChanges();

                    AppSession.CurrentPerson = account.Person;
                    UiHelper.ShowInfo("Профиль сохранен.");
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось сохранить профиль. " + ex.Message);
            }
        }

        private void ChoosePhotoButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp"
            };

            if (dialog.ShowDialog() == true)
            {
                var cropWindow = new PhotoCropWindow(dialog.FileName)
                {
                    Owner = this
                };

                if (cropWindow.ShowDialog() == true && cropWindow.CroppedImage != null)
                {
                    var relativePath = SaveCroppedImage(cropWindow.CroppedImage);
                    PhotoPathTextBox.Text = relativePath;
                    PhotoImage.Source = cropWindow.CroppedImage;
                }
            }
        }

        private void UpdatePhoto(string path)
        {
            var resolved = UiHelper.ResolvePath(path);
            if (string.IsNullOrWhiteSpace(resolved))
            {
                PhotoImage.Source = UiHelper.GetPlaceholderAvatar();
                return;
            }

            if (!Uri.TryCreate(resolved, UriKind.Absolute, out var uri))
            {
                PhotoImage.Source = UiHelper.GetPlaceholderAvatar();
                return;
            }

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

        private string SaveCroppedImage(BitmapSource image)
        {
            var relativeDir = Path.Combine("Ресурсы", "Пользователи");
            var fileName = $"user_{_accountId}_{DateTime.Now:yyyyMMddHHmmss}.png";

            var projectRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", ".."));
            var targetDir = Path.Combine(projectRoot, relativeDir);

            try
            {
                Directory.CreateDirectory(targetDir);
                return SaveImageToDirectory(image, targetDir, relativeDir, fileName);
            }
            catch
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var fallbackDir = Path.Combine(baseDir, relativeDir);
                Directory.CreateDirectory(fallbackDir);
                return SaveImageToDirectory(image, fallbackDir, relativeDir, fileName);
            }
        }

        private static string SaveImageToDirectory(BitmapSource image, string targetDir, string relativeDir, string fileName)
        {
            var fullPath = Path.Combine(targetDir, fileName);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
            {
                encoder.Save(stream);
            }

            return Path.Combine(relativeDir, fileName);
        }

        private void ShowPasswordCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            TogglePasswordVisibility();
        }

        private void NewPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (NewPasswordTextBox.Visibility == Visibility.Visible)
            {
                NewPasswordTextBox.Text = NewPasswordBox.Password;
            }
        }

        private void RepeatPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (RepeatPasswordTextBox.Visibility == Visibility.Visible)
            {
                RepeatPasswordTextBox.Text = RepeatPasswordBox.Password;
            }
        }

        private void TogglePasswordVisibility()
        {
            if (ShowPasswordCheckBox.IsChecked == true)
            {
                NewPasswordTextBox.Text = NewPasswordBox.Password;
                RepeatPasswordTextBox.Text = RepeatPasswordBox.Password;
                NewPasswordTextBox.Visibility = Visibility.Visible;
                RepeatPasswordTextBox.Visibility = Visibility.Visible;
                NewPasswordBox.Visibility = Visibility.Collapsed;
                RepeatPasswordBox.Visibility = Visibility.Collapsed;
                return;
            }

            NewPasswordBox.Password = NewPasswordTextBox.Text;
            RepeatPasswordBox.Password = RepeatPasswordTextBox.Text;
            NewPasswordBox.Visibility = Visibility.Visible;
            RepeatPasswordBox.Visibility = Visibility.Visible;
            NewPasswordTextBox.Visibility = Visibility.Collapsed;
            RepeatPasswordTextBox.Visibility = Visibility.Collapsed;
        }

        private void CountryComboBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (_isCountryFilterUpdating || CountryComboBox == null)
            {
                return;
            }

            var text = CountryComboBox.Text?.Trim();
            _isCountryFilterUpdating = true;

            IEnumerable<Country> filtered = _countries;
            if (!string.IsNullOrWhiteSpace(text))
            {
                filtered = _countries.Where(c => !string.IsNullOrWhiteSpace(c.NameRu) &&
                                                 c.NameRu.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            CountryComboBox.ItemsSource = filtered.ToList();
            CountryComboBox.IsDropDownOpen = true;

            var exact = _countries.FirstOrDefault(c => string.Equals(c.NameRu, text, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                CountryComboBox.SelectedItem = exact;
            }

            var textBox = CountryComboBox.Template.FindName("PART_EditableTextBox", CountryComboBox) as System.Windows.Controls.TextBox;
            if (textBox != null)
            {
                textBox.SelectionStart = textBox.Text.Length;
                textBox.SelectionLength = 0;
            }

            _isCountryFilterUpdating = false;
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            var window = new ParticipantWindow();
            window.Show();
            Close();
        }
    }
}
