using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace App1
{
    public static class UiHelper
    {
        private static ImageSource _placeholderAvatar;

        public static void ShowError(string message, string title = "Ошибка")
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        }

        public static void ShowWarning(string message, string title = "Предупреждение")
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        public static void ShowInfo(string message, string title = "Информация")
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public static string ResolvePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            if (File.Exists(path))
            {
                return path;
            }

            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var combined = Path.Combine(baseDir, path);
            if (File.Exists(combined))
            {
                return combined;
            }

            var projectRoot = Path.GetFullPath(Path.Combine(baseDir, "..", "..", ".."));
            var combinedRoot = Path.Combine(projectRoot, path);
            if (File.Exists(combinedRoot))
            {
                return combinedRoot;
            }

            return null;
        }

        public static ImageSource GetPlaceholderAvatar()
        {
            if (_placeholderAvatar != null)
            {
                return _placeholderAvatar;
            }

            var secondaryColor = (Color)ColorConverter.ConvertFromString("#ABCFCE");
            var accentColor = (Color)ColorConverter.ConvertFromString("#546F94");
            var secondaryBrush = new SolidColorBrush(secondaryColor);
            var accentBrush = new SolidColorBrush(accentColor);
            secondaryBrush.Freeze();
            accentBrush.Freeze();

            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(secondaryBrush, null, new EllipseGeometry(new Point(50, 50), 50, 50)));
            group.Children.Add(new GeometryDrawing(accentBrush, null, new EllipseGeometry(new Point(50, 36), 14, 14)));
            group.Children.Add(new GeometryDrawing(accentBrush, null, new RectangleGeometry(new Rect(30, 54, 40, 26), 10, 10)));

            var image = new DrawingImage(group);
            image.Freeze();
            _placeholderAvatar = image;
            return _placeholderAvatar;
        }

        public static string GetGreeting(DateTime now)
        {
            var hour = now.Hour;
            if (hour >= 6 && hour < 12)
            {
                return "Доброе утро";
            }
            if (hour >= 12 && hour < 18)
            {
                return "Добрый день";
            }
            if (hour >= 18 && hour < 24)
            {
                return "Добрый вечер";
            }
            return "Доброй ночи";
        }

        public static string GetNameWithPatronymic(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return string.Empty;
            }

            var parts = fullName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 3)
            {
                return string.Format("{0} {1}", parts[1], parts[2]);
            }

            return fullName;
        }
    }
}
