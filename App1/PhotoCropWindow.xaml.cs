using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace App1
{
    public partial class PhotoCropWindow : Window
    {
        private readonly BitmapImage _sourceBitmap;
        private bool _isSelecting;
        private bool _isDragging;
        private Point _startPoint;
        private double _dragStartLeft;
        private double _dragStartTop;
        private double _selectionSize;

        public BitmapSource CroppedImage { get; private set; }

        public PhotoCropWindow(string imagePath)
        {
            InitializeComponent();

            _sourceBitmap = new BitmapImage();
            _sourceBitmap.BeginInit();
            _sourceBitmap.CacheOption = BitmapCacheOption.OnLoad;
            _sourceBitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
            _sourceBitmap.EndInit();

            SourceImage.Source = _sourceBitmap;
            ImageCanvas.Width = _sourceBitmap.PixelWidth;
            ImageCanvas.Height = _sourceBitmap.PixelHeight;
            SourceImage.Width = _sourceBitmap.PixelWidth;
            SourceImage.Height = _sourceBitmap.PixelHeight;

            InitializeSelection();
        }

        private void InitializeSelection()
        {
            var maxSize = Math.Min(ImageCanvas.Width, ImageCanvas.Height);
            var size = maxSize * 0.6;
            if (size < 80)
            {
                size = maxSize;
            }

            var left = (ImageCanvas.Width - size) / 2;
            var top = (ImageCanvas.Height - size) / 2;
            SetSelection(left, top, size);
        }

        private void SetSelection(double left, double top, double size)
        {
            _selectionSize = size;
            SelectionRect.Width = size;
            SelectionRect.Height = size;
            Canvas.SetLeft(SelectionRect, left);
            Canvas.SetTop(SelectionRect, top);
            SelectionRect.Visibility = Visibility.Visible;
            UpdateMask();
        }

        private void ImageCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ImageCanvas.CaptureMouse();
            var pos = e.GetPosition(ImageCanvas);

            if (IsPointInsideSelection(pos))
            {
                _isDragging = true;
                _startPoint = pos;
                _dragStartLeft = Canvas.GetLeft(SelectionRect);
                _dragStartTop = Canvas.GetTop(SelectionRect);
            }
            else
            {
                _isSelecting = true;
                _startPoint = pos;
                SetSelection(pos.X, pos.Y, 1);
            }
        }

        private void ImageCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isSelecting && !_isDragging)
            {
                return;
            }

            var pos = e.GetPosition(ImageCanvas);

            if (_isSelecting)
            {
                var dx = pos.X - _startPoint.X;
                var dy = pos.Y - _startPoint.Y;
                var size = Math.Max(Math.Abs(dx), Math.Abs(dy));
                var minSize = Math.Min(60, Math.Min(ImageCanvas.Width, ImageCanvas.Height));
                size = Math.Max(size, minSize);
                size = Math.Min(size, Math.Min(ImageCanvas.Width, ImageCanvas.Height));

                var left = dx >= 0 ? _startPoint.X : _startPoint.X - size;
                var top = dy >= 0 ? _startPoint.Y : _startPoint.Y - size;

                left = Clamp(left, 0, ImageCanvas.Width - size);
                top = Clamp(top, 0, ImageCanvas.Height - size);

                SetSelection(left, top, size);
            }
            else if (_isDragging)
            {
                var left = _dragStartLeft + (pos.X - _startPoint.X);
                var top = _dragStartTop + (pos.Y - _startPoint.Y);

                left = Clamp(left, 0, ImageCanvas.Width - _selectionSize);
                top = Clamp(top, 0, ImageCanvas.Height - _selectionSize);

                SetSelection(left, top, _selectionSize);
            }
        }

        private void ImageCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _isSelecting = false;
            _isDragging = false;
            ImageCanvas.ReleaseMouseCapture();
        }

        private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            InitializeSelection();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            CroppedImage = CreateCroppedBitmap();
            DialogResult = CroppedImage != null;
        }

        private BitmapSource CreateCroppedBitmap()
        {
            if (SelectionRect.Visibility != Visibility.Visible || _selectionSize <= 0)
            {
                return null;
            }

            var left = (int)Math.Round(Canvas.GetLeft(SelectionRect));
            var top = (int)Math.Round(Canvas.GetTop(SelectionRect));
            var size = (int)Math.Round(_selectionSize);

            if (left < 0 || top < 0 || size <= 0)
            {
                return null;
            }

            if (left + size > _sourceBitmap.PixelWidth)
            {
                size = _sourceBitmap.PixelWidth - left;
            }

            if (top + size > _sourceBitmap.PixelHeight)
            {
                size = _sourceBitmap.PixelHeight - top;
            }

            if (size <= 0)
            {
                return null;
            }

            return new CroppedBitmap(_sourceBitmap, new Int32Rect(left, top, size, size));
        }

        private bool IsPointInsideSelection(Point point)
        {
            if (SelectionRect.Visibility != Visibility.Visible)
            {
                return false;
            }

            var left = Canvas.GetLeft(SelectionRect);
            var top = Canvas.GetTop(SelectionRect);
            return point.X >= left && point.X <= left + _selectionSize
                   && point.Y >= top && point.Y <= top + _selectionSize;
        }

        private void UpdateMask()
        {
            if (MaskPath == null || ImageCanvas == null || SelectionRect == null)
            {
                return;
            }

            var rect = new Rect(0, 0, ImageCanvas.Width, ImageCanvas.Height);
            var left = Canvas.GetLeft(SelectionRect);
            var top = Canvas.GetTop(SelectionRect);

            var outer = new RectangleGeometry(rect);
            var inner = new EllipseGeometry(new Rect(left, top, _selectionSize, _selectionSize));
            var combined = new CombinedGeometry(GeometryCombineMode.Exclude, outer, inner);
            MaskPath.Data = combined;
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }
}
