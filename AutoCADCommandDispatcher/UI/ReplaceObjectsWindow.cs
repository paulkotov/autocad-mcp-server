using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AutoCADCommandModel;

namespace AutoCADCommandDispatcher.UI
{
    public sealed class ReplaceObjectsWindow : Window
    {
        private readonly RadioButton _onlyThis;
        private readonly RadioButton _allMatching;
        private readonly ComboBox _anchor;

        public ReplaceObjectsWindow()
        {
            Title = "Замена объектов";
            Width = 440;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Brushes.White;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 14;

            _onlyThis = new RadioButton
            {
                Content = "Только этот объект",
                IsChecked = true,
                Margin = new Thickness(0, 0, 0, 8),
                GroupName = "scope"
            };
            _allMatching = new RadioButton
            {
                Content = "Все объекты того же типа и слоя (блоки — с тем же именем)",
                GroupName = "scope"
            };

            _anchor = new ComboBox { Margin = new Thickness(0, 8, 0, 0) };
            _anchor.Items.Add(new AnchorChoice("Нижний левый угол", ReplaceAnchor.LowerLeft));
            _anchor.Items.Add(new AnchorChoice("Нижний правый угол", ReplaceAnchor.LowerRight));
            _anchor.Items.Add(new AnchorChoice("Верхний левый угол", ReplaceAnchor.UpperLeft));
            _anchor.Items.Add(new AnchorChoice("Верхний правый угол", ReplaceAnchor.UpperRight));
            _anchor.Items.Add(new AnchorChoice("Центр", ReplaceAnchor.Center));
            _anchor.SelectedIndex = 0;

            var confirm = new Button
            {
                Content = "ОК",
                Width = 96,
                Height = 30,
                IsDefault = true,
                Margin = new Thickness(0, 0, 8, 0)
            };
            confirm.Click += OnConfirm;

            var cancel = new Button
            {
                Content = "Отмена",
                Width = 96,
                Height = 30,
                IsCancel = true
            };

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            buttons.Children.Add(confirm);
            buttons.Children.Add(cancel);

            var body = new StackPanel { Margin = new Thickness(20) };
            body.Children.Add(_onlyThis);
            body.Children.Add(_allMatching);
            body.Children.Add(new TextBlock
            {
                Text = "Точка совмещения",
                Margin = new Thickness(0, 16, 0, 0)
            });
            body.Children.Add(_anchor);
            body.Children.Add(buttons);
            Content = body;
        }

        public ReplaceScope Scope { get; private set; }

        public ReplaceAnchor Anchor { get; private set; }

        private void OnConfirm(object sender, RoutedEventArgs e)
        {
            Scope = _allMatching.IsChecked == true ? ReplaceScope.All : ReplaceScope.One;
            Anchor = (_anchor.SelectedItem as AnchorChoice)?.Anchor ?? ReplaceAnchor.LowerLeft;
            DialogResult = true;
        }

        private sealed class AnchorChoice
        {
            public AnchorChoice(string label, ReplaceAnchor anchor)
            {
                Label = label;
                Anchor = anchor;
            }

            public string Label { get; }

            public ReplaceAnchor Anchor { get; }

            public override string ToString()
            {
                return Label;
            }
        }
    }
}
