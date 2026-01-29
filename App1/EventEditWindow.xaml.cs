using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace App1
{
    public partial class EventEditWindow : Window
    {
        private readonly int? _eventId;
        private List<Direction> _directions = new List<Direction>();
        private List<City> _cities = new List<City>();
        private bool _isCityFilterUpdating;

        public EventEditWindow(int? eventId)
        {
            InitializeComponent();
            _eventId = eventId;
            LoadReferenceData();

            if (_eventId.HasValue)
            {
                TitleTextBlock.Text = "Редактирование мероприятия";
                LoadEvent();
            }
            else
            {
                TitleTextBlock.Text = "Добавление мероприятия";
                AddActivityButton.Visibility = Visibility.Collapsed;
            }
        }

        private void LoadReferenceData()
        {
            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    _directions = context.Direction.OrderBy(d => d.Name).ToList();
                    _cities = context.City.OrderBy(c => c.Name).ToList();
                }

                DirectionComboBox.ItemsSource = _directions;
                CityComboBox.ItemsSource = _cities;
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить справочники. " + ex.Message);
            }
        }

        private void LoadEvent()
        {
            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    var item = context.Event.FirstOrDefault(e => e.EventId == _eventId.Value);
                    if (item == null)
                    {
                        UiHelper.ShowError("Мероприятие не найдено.");
                        Close();
                        return;
                    }

                    NameTextBox.Text = item.Name;
                    DirectionComboBox.SelectedItem = _directions.FirstOrDefault(d => d.DirectionId == item.DirectionId);
                    CityComboBox.SelectedItem = _cities.FirstOrDefault(c => c.CityId == item.CityId);
                    StartDatePicker.SelectedDate = item.StartDate;
                    EndDatePicker.SelectedDate = item.EndDate;
                    DescriptionTextBox.Text = item.Description;
                    LogoPathTextBox.Text = item.LogoPath;
                    UpdateLogo(item.LogoPath);
                    UpdateTimeSlots();
                }
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось загрузить мероприятие. " + ex.Message);
            }
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var name = NameTextBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                UiHelper.ShowWarning("Название обязательно для заполнения.");
                return;
            }

            var direction = DirectionComboBox.SelectedItem as Direction;
            if (direction == null)
            {
                UiHelper.ShowWarning("Выберите направление.");
                return;
            }

            var city = CityComboBox.SelectedItem as City;
            if (city == null)
            {
                UiHelper.ShowWarning("Выберите город.");
                return;
            }

            if (!StartDatePicker.SelectedDate.HasValue || !EndDatePicker.SelectedDate.HasValue)
            {
                UiHelper.ShowWarning("Выберите даты начала и окончания.");
                return;
            }

            var startDate = StartDatePicker.SelectedDate.Value.Date;
            var endDate = EndDatePicker.SelectedDate.Value.Date;
            if (endDate < startDate)
            {
                UiHelper.ShowError("Дата окончания не может быть раньше даты начала.");
                return;
            }

            if (AppSession.CurrentAccount == null)
            {
                UiHelper.ShowWarning("Сессия истекла. Войдите снова.");
                return;
            }

            try
            {
                using (var context = new UP02_ConferenceEntities())
                {
                    Event entity;
                    if (_eventId.HasValue)
                    {
                        entity = context.Event.FirstOrDefault(ev => ev.EventId == _eventId.Value);
                        if (entity == null)
                        {
                            UiHelper.ShowError("Мероприятие не найдено.");
                            return;
                        }
                    }
                    else
                    {
                        var nextId = context.Event.Any() ? context.Event.Max(ev => ev.EventId) + 1 : 1;
                        entity = new Event
                        {
                            EventId = nextId,
                            WinnerParticipantId = null
                        };
                        context.Event.Add(entity);
                    }

                    entity.Name = name;
                    entity.DirectionId = direction.DirectionId;
                    entity.CityId = city.CityId;
                    entity.StartDate = startDate;
                    entity.EndDate = endDate;
                    entity.Description = DescriptionTextBox.Text?.Trim();
                    entity.LogoPath = string.IsNullOrWhiteSpace(LogoPathTextBox.Text) ? null : LogoPathTextBox.Text.Trim();
                    entity.OrganizerId = AppSession.CurrentAccount.AccountId;

                    context.SaveChanges();
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                UiHelper.ShowError("Не удалось сохранить мероприятие. " + ex.Message);
            }
        }

        private void ChooseLogoButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp"
            };

            if (dialog.ShowDialog() == true)
            {
                LogoPathTextBox.Text = dialog.FileName;
                UpdateLogo(dialog.FileName);
            }
        }

        private void UpdateLogo(string path)
        {
            var resolved = UiHelper.ResolvePath(path);
            if (string.IsNullOrWhiteSpace(resolved))
            {
                LogoImage.Source = null;
                return;
            }

            if (!Uri.TryCreate(resolved, UriKind.Absolute, out var uri))
            {
                LogoImage.Source = null;
                return;
            }

            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = uri;
                image.EndInit();
                LogoImage.Source = image;
            }
            catch
            {
                LogoImage.Source = null;
            }
        }

        private void DatePicker_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            UpdateTimeSlots();
        }

        private void CityComboBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (_isCityFilterUpdating || CityComboBox == null)
            {
                return;
            }

            var text = CityComboBox.Text?.Trim();
            _isCityFilterUpdating = true;

            IEnumerable<City> filtered = _cities;
            if (!string.IsNullOrWhiteSpace(text))
            {
                filtered = _cities.Where(c => !string.IsNullOrWhiteSpace(c.Name) &&
                                              c.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            CityComboBox.ItemsSource = filtered.ToList();
            CityComboBox.IsDropDownOpen = true;

            var exact = _cities.FirstOrDefault(c => string.Equals(c.Name, text, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                CityComboBox.SelectedItem = exact;
            }

            var textBox = CityComboBox.Template.FindName("PART_EditableTextBox", CityComboBox) as System.Windows.Controls.TextBox;
            if (textBox != null)
            {
                textBox.SelectionStart = textBox.Text.Length;
                textBox.SelectionLength = 0;
            }

            _isCityFilterUpdating = false;
        }

        private void UpdateTimeSlots()
        {
            if (!StartDatePicker.SelectedDate.HasValue || !EndDatePicker.SelectedDate.HasValue)
            {
                TimeSlotsListBox.ItemsSource = null;
                return;
            }

            var startDate = StartDatePicker.SelectedDate.Value.Date;
            var endDate = EndDatePicker.SelectedDate.Value.Date;
            if (endDate < startDate)
            {
                TimeSlotsListBox.ItemsSource = null;
                return;
            }

            var slots = new List<string>();
            for (var date = startDate; date <= endDate; date = date.AddDays(1))
            {
                var dayStart = date.AddHours(9);
                var dayEnd = date.AddHours(18);
                var current = dayStart;
                while (current.AddMinutes(90) <= dayEnd)
                {
                    slots.Add(current.ToString("dd.MM.yyyy HH:mm"));
                    current = current.AddMinutes(105);
                }
            }

            TimeSlotsListBox.ItemsSource = slots;
        }

        private void AddActivityButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_eventId.HasValue)
            {
                return;
            }

            var window = new ActivityEditWindow(null, _eventId.Value);
            window.ShowDialog();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
