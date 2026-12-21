using System;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;

using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Point = System.Windows.Point;

namespace TOTVSHub
{
    public static class UiTheme
    {
        public const string AppVersion = "3.15.5";
        public const string DefaultUpdateDriveUrl = "https://drive.google.com/drive/folders/1pQg_KaK9O5BuiwxVNaCD5ZmQAKjwQTxl?hl=pt-br";

        // Tom azul unico padronizado para todos os botoes azuis e toggles
        public const string PrimaryBlueHex = "#0284C7";
        public const string PrimaryBlueHoverHex = "#0EA5E9";
        public static readonly Brush PrimaryBlueBrush = BrushFromHex(PrimaryBlueHex);

        public static bool IsDark = true;

        public static Brush BgWindow { get; private set; }
        public static Brush BgHeader { get; private set; }
        public static Brush BgCard { get; private set; }
        public static Brush BgCardDim { get; private set; }
        public static Brush BgCardConsoleActive { get; private set; }
        public static Brush BgCardServiceActive { get; private set; }
        public static Brush BgInput { get; private set; }
        public static Brush BgSectionHeader { get; private set; }
        public static Brush BorderSubtle { get; private set; }
        public static Brush TextPrimary { get; private set; }
        public static Brush TextSecondary { get; private set; }
        public static Brush TextMuted { get; private set; }
        public static Brush TagBg { get; private set; }
        public static Brush NoteBannerBg { get; private set; }
        public static Brush NoteTextFg { get; private set; }
        public static string NeutralBtnHex { get; private set; }
        public static string NeutralBtnHoverHex { get; private set; }

        public static readonly Brush AccentGreen = BrushFromHex("#10B981");
        public static readonly Brush AccentAmber = BrushFromHex("#F59E0B");
        public static readonly Brush AccentLightBlue = BrushFromHex("#38BDF8");
        public static readonly Brush AccentRed = BrushFromHex("#EF4444");

        static UiTheme()
        {
            ApplyTheme(true);
        }

        public static void ApplyTheme(bool dark)
        {
            IsDark = dark;
            if (dark)
            {
                BgWindow = BrushFromHex("#0B0F19");
                BgHeader = BrushFromHex("#111827");
                BgCard = BrushFromHex("#151C2C");
                BgCardDim = BrushFromHex("#101522");
                BgCardConsoleActive = BrushFromHex("#112625");
                BgCardServiceActive = BrushFromHex("#13203B");
                BgInput = BrushFromHex("#0D1320");
                BgSectionHeader = BrushFromHex("#1A2336");
                BorderSubtle = BrushFromHex("#243044");
                TextPrimary = BrushFromHex("#F8FAFC");
                TextSecondary = BrushFromHex("#CBD5E1");
                TextMuted = BrushFromHex("#64748B");
                TagBg = BrushFromHex("#1E293B");
                NoteBannerBg = BrushFromHex("#132038");
                NoteTextFg = BrushFromHex("#F8FAFC");
                NeutralBtnHex = "#1E293B";
                NeutralBtnHoverHex = "#334155";
            }
            else
            {
                BgWindow = BrushFromHex("#F1F5F9");
                BgHeader = BrushFromHex("#FFFFFF");
                BgCard = BrushFromHex("#FFFFFF");
                BgCardDim = BrushFromHex("#E2E8F0");
                BgCardConsoleActive = BrushFromHex("#ECFDF5");
                BgCardServiceActive = BrushFromHex("#EFF6FF");
                BgInput = BrushFromHex("#F8FAFC");
                BgSectionHeader = BrushFromHex("#E2E8F0");
                BorderSubtle = BrushFromHex("#CBD5E1");
                TextPrimary = BrushFromHex("#0F172A");
                TextSecondary = BrushFromHex("#334155");
                TextMuted = BrushFromHex("#64748B");
                TagBg = BrushFromHex("#E2E8F0");
                NoteBannerBg = BrushFromHex("#E0F2FE");
                NoteTextFg = BrushFromHex("#0F172A");
                NeutralBtnHex = "#334155";
                NeutralBtnHoverHex = "#475569";
            }
        }

        public static Brush BrushFromHex(string hex)
        {
            return (SolidColorBrush)(new BrushConverter().ConvertFrom(hex));
        }

        public static string Pluralize(int count, string singular, string plural)
        {
            return string.Format("{0} {1}", count, count == 1 ? singular : plural);
        }

        public static void ApplyWindowChromeState(Window win, bool isMaximized)
        {
            WindowChrome chrome = WindowChrome.GetWindowChrome(win);
            if (chrome == null)
            {
                chrome = new WindowChrome();
                chrome.CaptionHeight = 0;
                chrome.GlassFrameThickness = new Thickness(0);
                WindowChrome.SetWindowChrome(win, chrome);
            }
            // Quando maximizado, ResizeBorderThickness = 0 permite arrastar pela borda superior sem interceptar como resize
            chrome.ResizeBorderThickness = isMaximized ? new Thickness(0) : new Thickness(6);
            chrome.CornerRadius = isMaximized ? new CornerRadius(0) : new CornerRadius(12);
        }

        public static string EnsureTotvsWhiteSvgInAppData(string appDataDir)
        {
            return TotvsLogo.EnsureTotvsWhiteSvgInAppData(appDataDir);
        }

        public static UIElement CreateTotvsWhiteSvgLogo(string cachedSvgPath, double targetHeight)
        {
            return TotvsLogo.CreateTotvsWhiteSvgLogo(cachedSvgPath, targetHeight);
        }

        public static Icon CreateTotvsTrayIcon(string cachedSvgPath)
        {
            return TotvsLogo.CreateTotvsTrayIcon(cachedSvgPath);
        }

        public static ImageSource CreateTotvsWindowImageSource(string cachedSvgPath)
        {
            return TotvsLogo.CreateTotvsWindowImageSource(cachedSvgPath);
        }

        // Toggle Switch moderno padronizado com o mesmo tom azul (#0284C7)
        public static UIElement CreateModernToggleSwitch(bool initialState, string onLabel, string offLabel, Action<bool> onChanged)
        {
            bool state = initialState;

            StackPanel container = new StackPanel();
            container.Orientation = Orientation.Horizontal;
            container.VerticalAlignment = VerticalAlignment.Center;
            container.Cursor = Cursors.Hand;

            TextBlock stateLabel = new TextBlock();
            stateLabel.Text = state ? onLabel : offLabel;
            stateLabel.Foreground = state ? AccentLightBlue : TextSecondary;
            stateLabel.FontSize = 12;
            stateLabel.FontWeight = FontWeights.Bold;
            stateLabel.MinWidth = 42;
            stateLabel.TextAlignment = TextAlignment.Right;
            stateLabel.Margin = new Thickness(0, 0, 8, 0);
            stateLabel.VerticalAlignment = VerticalAlignment.Center;

            Border track = new Border();
            track.Width = 48;
            track.Height = 24;
            track.CornerRadius = new CornerRadius(12);
            track.Background = state ? BrushFromHex(PrimaryBlueHex) : BrushFromHex("#334155");
            track.BorderBrush = state ? BrushFromHex(PrimaryBlueHoverHex) : BrushFromHex("#475569");
            track.BorderThickness = new Thickness(1);

            Border thumb = new Border();
            thumb.Width = 18;
            thumb.Height = 18;
            thumb.CornerRadius = new CornerRadius(9);
            thumb.Background = Brushes.White;
            thumb.HorizontalAlignment = HorizontalAlignment.Left;
            thumb.VerticalAlignment = VerticalAlignment.Center;

            TranslateTransform thumbTrans = new TranslateTransform(state ? 26 : 2, 0);
            thumb.RenderTransform = thumbTrans;
            track.Child = thumb;

            container.Children.Add(stateLabel);
            container.Children.Add(track);

            Action doToggle = delegate
            {
                state = !state;
                stateLabel.Text = state ? onLabel : offLabel;
                stateLabel.Foreground = state ? AccentLightBlue : TextSecondary;
                track.Background = state ? BrushFromHex(PrimaryBlueHex) : BrushFromHex("#334155");
                track.BorderBrush = state ? BrushFromHex(PrimaryBlueHoverHex) : BrushFromHex("#475569");

                DoubleAnimation anim = new DoubleAnimation();
                anim.To = state ? 26 : 2;
                anim.Duration = TimeSpan.FromMilliseconds(160);
                anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                thumbTrans.BeginAnimation(TranslateTransform.XProperty, anim);

                if (onChanged != null)
                    onChanged(state);
            };

            container.Tag = doToggle;
            container.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
            };

            container.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                doToggle();
            };

            return container;
        }

        // Animacao Vetorial de Loading para primeira varredura
        public static UIElement CreateVectorLoadingScreen(string cachedSvgPath)
        {
            Border wrapper = new Border();
            wrapper.Background = BgCard;
            wrapper.BorderBrush = BorderSubtle;
            wrapper.BorderThickness = new Thickness(1);
            wrapper.CornerRadius = new CornerRadius(14);
            wrapper.Padding = new Thickness(40, 52, 40, 52);
            wrapper.Margin = new Thickness(0, 14, 0, 0);

            StackPanel stack = new StackPanel();
            stack.HorizontalAlignment = HorizontalAlignment.Center;
            stack.VerticalAlignment = VerticalAlignment.Center;

            Grid spinnerHost = new Grid();
            spinnerHost.Width = 96;
            spinnerHost.Height = 96;
            spinnerHost.HorizontalAlignment = HorizontalAlignment.Center;

            System.Windows.Shapes.Path outerArc = new System.Windows.Shapes.Path();
            outerArc.Data = Geometry.Parse("M 48,4 A 44,44 0 1 1 10,68");
            outerArc.Stroke = BrushFromHex(PrimaryBlueHoverHex);
            outerArc.StrokeThickness = 2.6;
            outerArc.StrokeStartLineCap = PenLineCap.Round;
            outerArc.StrokeEndLineCap = PenLineCap.Round;
            outerArc.RenderTransformOrigin = new Point(0.5, 0.5);
            RotateTransform rtOuter = new RotateTransform(0);
            outerArc.RenderTransform = rtOuter;

            DoubleAnimation animOuter = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(1250));
            animOuter.RepeatBehavior = RepeatBehavior.Forever;
            rtOuter.BeginAnimation(RotateTransform.AngleProperty, animOuter);

            System.Windows.Shapes.Path innerArc = new System.Windows.Shapes.Path();
            innerArc.Data = Geometry.Parse("M 48,14 A 34,34 0 1 0 74,64");
            innerArc.Stroke = BrushFromHex(PrimaryBlueHex);
            innerArc.StrokeThickness = 2.4;
            innerArc.StrokeStartLineCap = PenLineCap.Round;
            innerArc.StrokeEndLineCap = PenLineCap.Round;
            innerArc.RenderTransformOrigin = new Point(0.5, 0.5);
            RotateTransform rtInner = new RotateTransform(0);
            innerArc.RenderTransform = rtInner;

            DoubleAnimation animInner = new DoubleAnimation(360, 0, TimeSpan.FromMilliseconds(1750));
            animInner.RepeatBehavior = RepeatBehavior.Forever;
            rtInner.BeginAnimation(RotateTransform.AngleProperty, animInner);

            UIElement centerLogo = TotvsLogo.CreateTotvsWhiteSvgLogo(cachedSvgPath, 26);

            spinnerHost.Children.Add(outerArc);
            spinnerHost.Children.Add(innerArc);
            spinnerHost.Children.Add(centerLogo);
            stack.Children.Add(spinnerHost);

            TextBlock title = new TextBlock();
            title.Text = "Buscando ambientes TOTVS...";
            title.Foreground = TextPrimary;
            title.FontSize = 15;
            title.FontWeight = FontWeights.Bold;
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 18, 0, 4);
            stack.Children.Add(title);

            TextBlock sub = new TextBlock();
            sub.Text = "Escaneando diretórios, serviços do Windows e processos ativos";
            sub.Foreground = TextSecondary;
            sub.FontSize = 12;
            sub.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(sub);

            wrapper.Child = stack;
            return wrapper;
        }

        public static void InstallCustomBlueScrollBar(Application app)
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' " +
                "       TargetType='{x:Type ScrollBar}'>" +
                "  <Style.Resources>" +
                "    <ControlTemplate x:Key='HorizontalThumbTemplate' TargetType='{x:Type Thumb}'>" +
                "      <Border x:Name='ThumbBorder' Background='#0284C7' CornerRadius='5' Height='10' MinWidth='28' VerticalAlignment='Center'/>" +
                "      <ControlTemplate.Triggers>" +
                "        <Trigger Property='IsMouseOver' Value='true'>" +
                "          <Setter TargetName='ThumbBorder' Property='Background' Value='#0EA5E9'/>" +
                "        </Trigger>" +
                "        <Trigger Property='IsDragging' Value='true'>" +
                "          <Setter TargetName='ThumbBorder' Property='Background' Value='#38BDF8'/>" +
                "        </Trigger>" +
                "      </ControlTemplate.Triggers>" +
                "    </ControlTemplate>" +
                "    <ControlTemplate x:Key='VerticalThumbTemplate' TargetType='{x:Type Thumb}'>" +
                "      <Border x:Name='ThumbBorder' Background='#0284C7' CornerRadius='5' Width='10' MinHeight='28' HorizontalAlignment='Center'/>" +
                "      <ControlTemplate.Triggers>" +
                "        <Trigger Property='IsMouseOver' Value='true'>" +
                "          <Setter TargetName='ThumbBorder' Property='Background' Value='#0EA5E9'/>" +
                "        </Trigger>" +
                "        <Trigger Property='IsDragging' Value='true'>" +
                "          <Setter TargetName='ThumbBorder' Property='Background' Value='#38BDF8'/>" +
                "        </Trigger>" +
                "      </ControlTemplate.Triggers>" +
                "    </ControlTemplate>" +
                "    <ControlTemplate x:Key='HorizontalScrollBarTemplate' TargetType='{x:Type ScrollBar}'>" +
                "      <Grid Height='14' Background='Transparent' Margin='2,1,2,1'>" +
                "        <Border Background='#1E293B' Opacity='0.40' CornerRadius='5' Height='10' VerticalAlignment='Center'/>" +
                "        <Track x:Name='PART_Track' IsDirectionReversed='false' Focusable='false'>" +
                "          <Track.Thumb>" +
                "            <Thumb Template='{StaticResource HorizontalThumbTemplate}'/>" +
                "          </Track.Thumb>" +
                "          <Track.IncreaseRepeatButton>" +
                "            <RepeatButton Command='ScrollBar.PageRightCommand' Opacity='0' Focusable='false'/>" +
                "          </Track.IncreaseRepeatButton>" +
                "          <Track.DecreaseRepeatButton>" +
                "            <RepeatButton Command='ScrollBar.PageLeftCommand' Opacity='0' Focusable='false'/>" +
                "          </Track.DecreaseRepeatButton>" +
                "        </Track>" +
                "      </Grid>" +
                "    </ControlTemplate>" +
                "    <ControlTemplate x:Key='VerticalScrollBarTemplate' TargetType='{x:Type ScrollBar}'>" +
                "      <Grid Width='14' Background='Transparent' Margin='1,2,1,2'>" +
                "        <Border Background='#1E293B' Opacity='0.40' CornerRadius='5' Width='10' HorizontalAlignment='Center'/>" +
                "        <Track x:Name='PART_Track' IsDirectionReversed='true' Focusable='false'>" +
                "          <Track.Thumb>" +
                "            <Thumb Template='{StaticResource VerticalThumbTemplate}'/>" +
                "          </Track.Thumb>" +
                "          <Track.IncreaseRepeatButton>" +
                "            <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='false'/>" +
                "          </Track.IncreaseRepeatButton>" +
                "          <Track.DecreaseRepeatButton>" +
                "            <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='false'/>" +
                "          </Track.DecreaseRepeatButton>" +
                "        </Track>" +
                "      </Grid>" +
                "    </ControlTemplate>" +
                "  </Style.Resources>" +
                "  <Setter Property='Stylus.IsFlicksEnabled' Value='false'/>" +
                "  <Setter Property='Background' Value='Transparent'/>" +
                "  <Setter Property='Width' Value='14'/>" +
                "  <Setter Property='MinWidth' Value='14'/>" +
                "  <Setter Property='Template' Value='{StaticResource VerticalScrollBarTemplate}'/>" +
                "  <Style.Triggers>" +
                "    <Trigger Property='Orientation' Value='Horizontal'>" +
                "      <Setter Property='Width' Value='Auto'/>" +
                "      <Setter Property='MinWidth' Value='0'/>" +
                "      <Setter Property='Height' Value='14'/>" +
                "      <Setter Property='MinHeight' Value='14'/>" +
                "      <Setter Property='Template' Value='{StaticResource HorizontalScrollBarTemplate}'/>" +
                "    </Trigger>" +
                "  </Style.Triggers>" +
                "</Style>";

            Style sbStyle = (Style)XamlReader.Parse(xaml);
            app.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = sbStyle;
        }

        public static System.Windows.Shapes.Path CreateThinRefreshIcon(Brush strokeBrush)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 20,11 A 8,8 0 1 0 17.6,17.6 M 20,4 L 20,11 L 13,11");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.75;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = 18;
            icon.Height = 18;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.RenderTransformOrigin = new Point(0.5, 0.5);
            icon.RenderTransform = new RotateTransform(0);
            return icon;
        }

        public static UIElement CreateHamburgerIcon(Brush strokeBrush)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 3,6 L 21,6 M 3,12 L 21,12 M 3,18 L 21,18");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.9;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.Width = 18;
            icon.Height = 18;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            return icon;
        }

        public static UIElement CreateLargeThinLeftArrowIcon(Brush strokeBrush)
        {
            System.Windows.Shapes.Path arrow = new System.Windows.Shapes.Path();
            arrow.Data = Geometry.Parse("M 20,12 L 4,12 M 11,5 L 4,12 L 11,19");
            arrow.Stroke = strokeBrush;
            arrow.StrokeThickness = 1.85;
            arrow.StrokeStartLineCap = PenLineCap.Round;
            arrow.StrokeEndLineCap = PenLineCap.Round;
            arrow.StrokeLineJoin = PenLineJoin.Round;
            arrow.Width = 22;
            arrow.Height = 22;
            arrow.Stretch = Stretch.Uniform;
            arrow.VerticalAlignment = VerticalAlignment.Center;
            return arrow;
        }

        public static UIElement CreateThinBellIcon(Brush strokeBrush)
        {
            System.Windows.Shapes.Path bell = new System.Windows.Shapes.Path();
            bell.Data = Geometry.Parse("M 18,8 A 6,6 0 0 0 6,8 C 6,15 3,17 3,17 L 21,17 C 21,17 18,15 18,8 Z M 13.73,21 A 2,2 0 0 1 10.27,21");
            bell.Stroke = strokeBrush;
            bell.StrokeThickness = 1.7;
            bell.StrokeStartLineCap = PenLineCap.Round;
            bell.StrokeEndLineCap = PenLineCap.Round;
            bell.StrokeLineJoin = PenLineJoin.Round;
            bell.Width = 18;
            bell.Height = 18;
            bell.Stretch = Stretch.Uniform;
            bell.VerticalAlignment = VerticalAlignment.Center;
            return bell;
        }

        // Icone de Lapis (Configurar card - sem fundo)
        public static UIElement CreatePencilIcon(Brush strokeBrush, double size = 16)
        {
            System.Windows.Shapes.Path pencil = new System.Windows.Shapes.Path();
            pencil.Data = Geometry.Parse("M 17,3 A 2.8,2.8 0 1 1 21,7 L 7.5,20.5 L 2,22 L 3.5,16.5 Z");
            pencil.Stroke = strokeBrush;
            pencil.StrokeThickness = 1.8;
            pencil.StrokeStartLineCap = PenLineCap.Round;
            pencil.StrokeEndLineCap = PenLineCap.Round;
            pencil.StrokeLineJoin = PenLineJoin.Round;
            pencil.Width = size;
            pencil.Height = size;
            pencil.Stretch = Stretch.Uniform;
            pencil.VerticalAlignment = VerticalAlignment.Center;
            return pencil;
        }

        // Icone de Olho (Ocultar card - sem fundo)
        public static UIElement CreateEyeIcon(Brush strokeBrush, double size = 17)
        {
            System.Windows.Shapes.Path eye = new System.Windows.Shapes.Path();
            eye.Data = Geometry.Parse("M 1,12 C 1,12 5,4 12,4 C 19,4 23,12 23,12 C 23,12 19,20 12,20 C 5,20 1,12 1,12 Z M 12,15 A 3,3 0 1 0 12,9 A 3,3 0 1 0 12,15 Z");
            eye.Stroke = strokeBrush;
            eye.StrokeThickness = 1.8;
            eye.StrokeLineJoin = PenLineJoin.Round;
            eye.Width = size;
            eye.Height = size;
            eye.Stretch = Stretch.Uniform;
            eye.VerticalAlignment = VerticalAlignment.Center;
            return eye;
        }

        // Icone de Olho Cortado (Desocultar card - sem fundo)
        public static UIElement CreateEyeOffIcon(Brush strokeBrush, double size = 17)
        {
            System.Windows.Shapes.Path eyeOff = new System.Windows.Shapes.Path();
            eyeOff.Data = Geometry.Parse("M 17.94,17.94 A 10.07,10.07 0 0 1 12,20 C 5,20 1,12 1,12 A 18.45,18.45 0 0 1 5.06,5.06 M 9.9,4.24 A 9.12,9.12 0 0 1 12,4 C 19,4 23,12 23,12 A 18.5,18.5 0 0 1 20.84,15.18 M 1,1 L 23,23");
            eyeOff.Stroke = strokeBrush;
            eyeOff.StrokeThickness = 1.8;
            eyeOff.StrokeStartLineCap = PenLineCap.Round;
            eyeOff.StrokeEndLineCap = PenLineCap.Round;
            eyeOff.StrokeLineJoin = PenLineJoin.Round;
            eyeOff.Width = size;
            eyeOff.Height = size;
            eyeOff.Stretch = Stretch.Uniform;
            eyeOff.VerticalAlignment = VerticalAlignment.Center;
            return eyeOff;
        }

        // Icone vetorial de Pasta
        public static UIElement CreateFolderIcon(Brush fillBrush, double size)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 3,5 C 2.4,5 2,5.4 2,6 L 2,18 C 2,19.1 2.9,20 4,20 L 20,20 C 21.1,20 22,19.1 22,18 L 22,8 C 22,6.9 21.1,6 20,6 L 12,6 L 10,4 L 4,4 C 3.4,4 3,4.4 3,5 Z");
            icon.Fill = fillBrush;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            return icon;
        }

        // Icone vetorial de Lupa
        public static UIElement CreateSearchIcon()
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 11,2 A 9,9 0 1 0 16.6,18.0 L 21.3,22.7 A 1.2,1.2 0 0 0 23.0,21.0 L 18.3,16.3 A 9,9 0 0 0 11,2 Z M 11,4.4 A 6.6,6.6 0 1 1 4.4,11 A 6.6,6.6 0 0 1 11,4.4 Z");
            icon.Fill = TextMuted;
            icon.Width = 14;
            icon.Height = 14;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.Margin = new Thickness(0, 0, 8, 0);
            icon.IsHitTestVisible = false;
            return icon;
        }

        // Icone de Play (Comecar video / Iniciar)
        public static UIElement CreatePlayIcon(Brush fillOrStrokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 6,4 L 19,12 L 6,20 Z");
            icon.Fill = fillOrStrokeBrush;
            icon.Stroke = fillOrStrokeBrush;
            icon.StrokeThickness = 1.4;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Console / Terminal (Iniciar como Console)
        public static UIElement CreateTerminalPlayIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 3,5 C 3,3.9 3.9,3 5,3 L 19,3 C 20.1,3 21,3.9 21,5 L 21,19 C 21,20.1 20.1,21 19,21 L 5,21 C 3.9,21 3,20.1 3,19 Z M 7,9 L 11,12.5 L 7,16 M 12.5,16 L 17,16");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.9;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone dedicado para Iniciar como Servico Windows (Servidor / Daemon em pilha)
        public static UIElement CreateWindowsServiceStartIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 3,4 C 3,3.4 3.4,3 4,3 L 20,3 C 20.6,3 21,3.4 21,4 L 21,9.5 C 21,10.1 20.6,10.5 20,10.5 L 4,10.5 C 3.4,10.5 3,10.1 3,9.5 Z M 3,14.5 C 3,13.9 3.4,13.5 4,13.5 L 20,13.5 C 20.6,13.5 21,13.9 21,14.5 L 21,20 C 21,20.6 20.6,21 20,21 L 4,21 C 3.4,21 3,20.6 3,20 Z M 6.8,6.75 L 7.2,6.75 M 11,6.75 L 17.5,6.75 M 6.8,17.25 L 7.2,17.25 M 11,17.25 L 17.5,17.25");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.85;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Servico Windows (Engrenagem limpa)
        public static UIElement CreateServiceGearIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 12,8.5 A 3.5,3.5 0 1 0 12,15.5 A 3.5,3.5 0 1 0 12,8.5 Z M 19.4,15 A 1.65,1.65 0 0 0 19.73,16.82 L 19.79,16.88 A 2,2 0 1 1 16.96,19.71 L 16.9,19.65 A 1.65,1.65 0 0 0 15.08,19.32 A 1.65,1.65 0 0 0 14,20.84 L 14,21 A 2,2 0 1 1 10,21 L 10,20.91 A 1.65,1.65 0 0 0 8.92,19.4 A 1.65,1.65 0 0 0 7.1,19.73 L 7.04,19.79 A 2,2 0 1 1 4.21,16.96 L 4.27,16.9 A 1.65,1.65 0 0 0 4.6,15.08 A 1.65,1.65 0 0 0 3.08,14 L 3,14 A 2,2 0 1 1 3,10 L 3.09,10 A 1.65,1.65 0 0 0 4.6,8.92 A 1.65,1.65 0 0 0 4.27,7.1 L 4.21,7.04 A 2,2 0 1 1 7.04,4.21 L 7.1,4.27 A 1.65,1.65 0 0 0 8.92,4.6 L 9,4.6 A 1.65,1.65 0 0 0 10,3.09 L 10,3 A 2,2 0 1 1 14,3 L 14,3.09 A 1.65,1.65 0 0 0 15,4.6 A 1.65,1.65 0 0 0 16.82,4.27 L 16.88,4.21 A 2,2 0 1 1 19.71,7.04 L 19.65,7.1 A 1.65,1.65 0 0 0 19.32,8.92 L 19.32,9 A 1.65,1.65 0 0 0 20.84,10 L 21,10 A 2,2 0 1 1 21,14 L 20.91,14 A 1.65,1.65 0 0 0 19.4,15 Z");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.75;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Dicionario / Livro aberto (Atualizar dicionario - Expedicao Continua)
        public static UIElement CreateDictionaryBookIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 2,5 C 2,4.4 2.4,4 3,4 L 8.5,4 C 10.4,4 12,5.3 12,7 L 12,20 C 12,18.6 10.6,17.5 8.8,17.5 L 3,17.5 C 2.4,17.5 2,17.1 2,16.5 Z M 22,5 C 22,4.4 21.6,4 21,4 L 15.5,4 C 13.6,4 12,5.3 12,7 L 12,20 C 12,18.6 13.4,17.5 15.2,17.5 L 21,17.5 C 21.6,17.5 22,17.1 22,16.5 Z M 5.5,8.5 L 9,8.5 M 5.5,12 L 9,12 M 15,8.5 L 18.5,8.5 M 15,12 L 18.5,12");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.75;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone oficial estilizado do Visual Studio Code (fita azul)
        public static UIElement CreateVsCodeRibbonIcon(double size = 14)
        {
            Viewbox vb = new Viewbox();
            vb.Width = size;
            vb.Height = size;
            vb.Stretch = Stretch.Uniform;
            vb.VerticalAlignment = VerticalAlignment.Center;
            vb.HorizontalAlignment = HorizontalAlignment.Center;

            Canvas cv = new Canvas();
            cv.Width = 24;
            cv.Height = 24;

            // Faixa traseira escura
            System.Windows.Shapes.Path pBack = new System.Windows.Shapes.Path();
            pBack.Data = Geometry.Parse("M 17.5,2.2 L 21.8,4.3 L 21.8,19.7 L 17.5,21.8 L 17.5,2.2 Z");
            pBack.Fill = BrushFromHex("#1F9CF0");
            cv.Children.Add(pBack);

            // Diagonal inferior
            System.Windows.Shapes.Path pBottom = new System.Windows.Shapes.Path();
            pBottom.Data = Geometry.Parse("M 2.3,8.5 L 4.3,6.9 L 17.5,16.9 L 17.5,21.8 L 2.3,8.5 Z");
            pBottom.Fill = BrushFromHex("#0065A9");
            cv.Children.Add(pBottom);

            // Diagonal superior
            System.Windows.Shapes.Path pTop = new System.Windows.Shapes.Path();
            pTop.Data = Geometry.Parse("M 2.3,15.5 L 4.3,17.1 L 17.5,7.1 L 17.5,2.2 L 2.3,15.5 Z");
            pTop.Fill = BrushFromHex("#007ACC");
            cv.Children.Add(pTop);

            vb.Child = cv;
            return vb;
        }

        // Icone de X (Parar)
        public static UIElement CreateStopXIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 6,6 L 18,18 M 18,6 L 6,18");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 2.2;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Reiniciar padrao (Seta circular)
        public static UIElement CreateRestartIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 20,11 A 8,8 0 1 0 17.6,17.6 M 20,4 L 20,11 L 13,11");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 2.0;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Balao de Comentario (Anotacao do card)
        public static UIElement CreateCommentBubbleIcon(Brush strokeBrush, double size = 16)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 21,15 A 2,2 0 0 1 19,17 L 7,17 L 3,21 L 3,5 A 2,2 0 0 1 5,3 L 19,3 A 2,2 0 0 1 21,5 Z");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.8;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone Worldwide / Globo (Links web)
        public static UIElement CreateGlobeIcon(Brush strokeBrush, double size = 12)
        {
            System.Windows.Shapes.Path globe = new System.Windows.Shapes.Path();
            globe.Data = Geometry.Parse("M 12,2 A 10,10 0 1 0 12,22 A 10,10 0 1 0 12,2 Z M 2,12 L 22,12 M 12,2 A 15,10 0 0 1 12,22 A 15,10 0 0 1 12,2 Z");
            globe.Stroke = strokeBrush;
            globe.StrokeThickness = 1.5;
            globe.Width = size;
            globe.Height = size;
            globe.Stretch = Stretch.Uniform;
            globe.VerticalAlignment = VerticalAlignment.Center;
            return globe;
        }

        // Icone de Seta Diagonal Superior Direita (Links externos / web)
        public static UIElement CreateDiagonalArrowIcon(Brush strokeBrush, double size = 10)
        {
            System.Windows.Shapes.Path arrow = new System.Windows.Shapes.Path();
            arrow.Data = Geometry.Parse("M 7,17 L 17,7 M 8,7 L 17,7 L 17,16");
            arrow.Stroke = strokeBrush;
            arrow.StrokeThickness = 1.8;
            arrow.StrokeStartLineCap = PenLineCap.Round;
            arrow.StrokeEndLineCap = PenLineCap.Round;
            arrow.StrokeLineJoin = PenLineJoin.Round;
            arrow.Width = size;
            arrow.Height = size;
            arrow.Stretch = Stretch.Uniform;
            arrow.VerticalAlignment = VerticalAlignment.Center;
            return arrow;
        }

        public const double WebButtonWidth = 144;

        // Conteudo visual para botoes de links web: [Globo] [Label] ........ [↗]
        // Seta diagonal sempre alinhada a direita do botao; Globo e Label alinhados a esquerda
        public static UIElement CreateWebLinkContent(string label)
        {
            DockPanel dock = new DockPanel();
            dock.LastChildFill = true;
            dock.VerticalAlignment = VerticalAlignment.Center;
            dock.HorizontalAlignment = HorizontalAlignment.Stretch;

            FrameworkElement arrow = (FrameworkElement)CreateDiagonalArrowIcon(Brushes.White, 10);
            arrow.Margin = new Thickness(6, 0, 0, 0);
            arrow.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(arrow, Dock.Right);
            dock.Children.Add(arrow);

            StackPanel leftGroup = new StackPanel();
            leftGroup.Orientation = Orientation.Horizontal;
            leftGroup.VerticalAlignment = VerticalAlignment.Center;
            leftGroup.HorizontalAlignment = HorizontalAlignment.Left;

            TextBlock txt = new TextBlock();
            txt.Text = label;
            txt.Foreground = Brushes.White;
            txt.FontSize = 11;
            txt.FontWeight = FontWeights.SemiBold;
            txt.VerticalAlignment = VerticalAlignment.Center;
            txt.TextTrimming = TextTrimming.CharacterEllipsis;
            leftGroup.Children.Add(txt);

            dock.Children.Add(leftGroup);

            return dock;
        }

        // Cria botao de link web padronizado na largura do maior item (WebServices = 128px)
        public static Button CreateWebLinkButton(string label, string normalHex, string hoverHex)
        {
            Button btn = CreateActionButton(CreateWebLinkContent(label), normalHex, hoverHex);
            btn.Width = WebButtonWidth;
            btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            btn.Padding = new Thickness(9, 4, 9, 4);
            btn.Margin = new Thickness(0, 2, 0, 2);
            return btn;
        }

        // Icone de maximizar (1 janela) e restaurar (aba dupla sobreposta)
        public static UIElement CreateWindowStateGlyph(bool isMaximized, Brush strokeBrush)
        {
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path();
            if (isMaximized)
            {
                // Aba dupla (duas janelas sobrepostas para restaurar da tela cheia)
                p.Data = Geometry.Parse("M 6,8 L 16,8 L 16,18 L 6,18 Z M 9,8 L 9,5 L 19,5 L 19,15 L 16,15");
            }
            else
            {
                // Janela unica para maximizar
                p.Data = Geometry.Parse("M 5,5 L 19,5 L 19,19 L 5,19 Z");
            }
            p.Stroke = strokeBrush;
            p.StrokeThickness = 1.5;
            p.StrokeLineJoin = PenLineJoin.Round;
            p.Width = 13;
            p.Height = 13;
            p.Stretch = Stretch.Uniform;
            p.VerticalAlignment = VerticalAlignment.Center;
            p.HorizontalAlignment = HorizontalAlignment.Center;
            return p;
        }

        public static Button CreateFramelessIconButton(UIElement iconElement, string tooltip)
        {
            Button btn = new Button();
            btn.Content = iconElement;
            btn.Background = Brushes.Transparent;
            btn.BorderThickness = new Thickness(0);
            btn.Padding = new Thickness(6);
            btn.Cursor = Cursors.Hand;
            btn.ToolTip = tooltip;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.72));
            tpl.Triggers.Add(hover);

            btn.Template = tpl;
            return btn;
        }

        public static Button CreateActionButton(object content, string normalHex, string hoverHex)
        {
            Button btn = new Button();
            btn.Content = content;
            btn.Foreground = Brushes.White;
            btn.Background = BrushFromHex(normalHex);
            btn.FontSize = 12;
            btn.FontWeight = FontWeights.SemiBold;
            btn.Padding = new Thickness(11, 6, 11, 6);
            btn.Cursor = Cursors.Hand;
            btn.BorderThickness = new Thickness(0);

            btn.HorizontalContentAlignment = HorizontalAlignment.Center;
            btn.VerticalContentAlignment = VerticalAlignment.Center;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "bd";
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            FrameworkElementFactory contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
            borderFactory.AppendChild(contentFactory);

            tpl.VisualTree = borderFactory;

            MultiTrigger hoverTrigger = new MultiTrigger();
            hoverTrigger.Conditions.Add(new Condition(UIElement.IsMouseOverProperty, true));
            hoverTrigger.Conditions.Add(new Condition(UIElement.IsEnabledProperty, true));
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, BrushFromHex(hoverHex), "bd"));
            tpl.Triggers.Add(hoverTrigger);

            Trigger disabledTrigger = new Trigger();
            disabledTrigger.Property = UIElement.IsEnabledProperty;
            disabledTrigger.Value = false;
            disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.38));
            disabledTrigger.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Arrow));
            tpl.Triggers.Add(disabledTrigger);

            btn.Template = tpl;
            return btn;
        }

        // Icone de Tres Pontos Vertical (⋮ / Mais opcoes do card)
        public static UIElement CreateThreeDotsIcon(Brush fillBrush, double size = 16)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 10,3 A 1.8,1.8 0 1 0 10,6.6 A 1.8,1.8 0 1 0 10,3 M 10,9 A 1.8,1.8 0 1 0 10,12.6 A 1.8,1.8 0 1 0 10,9 M 10,15 A 1.8,1.8 0 1 0 10,18.6 A 1.8,1.8 0 1 0 10,15");
            icon.Fill = fillBrush;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Copiar (Duas paginas sobrepostas)
        public static UIElement CreateCopyIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 8,7 L 16,7 C 16.6,7 17,7.4 17,8 L 17,17 C 17,17.6 16.6,18 16,18 L 8,18 C 7.4,18 7,17.6 7,17 L 7,8 C 7,7.4 7.4,7 8,7 Z M 5,14 L 4,14 C 3.4,14 3,13.6 3,13 L 3,4 C 3,3.4 3.4,3 4,3 L 13,3 C 13.6,3 14,3.4 14,4 L 14,5");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.6;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Historico / Logs
        public static UIElement CreateHistoryIcon(Brush strokeBrush, double size = 12)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 3,12 A 9,9 0 1 0 6.2,5.6 L 3,3 M 3,8 L 3,3 L 8,3 M 12,7 L 12,12 L 15,14");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.8;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Calendario / Versao Diaria (D-1)
        public static UIElement CreateCalendarIcon(Brush strokeBrush, double size = 12)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 3,5 C 3,3.5 3.5,3 5,3 L 19,3 C 20.5,3 21,3.5 21,5 L 21,19 C 21,20.5 20.5,21 19,21 L 5,21 C 3.5,21 3,20.5 3,19 Z M 16,1 L 16,5 M 8,1 L 8,5 M 3,9 L 21,9 M 8,13 L 8.1,13 M 12,13 L 12.1,13 M 16,13 L 16.1,13 M 8,17 L 8.1,17 M 12,17 L 12.1,17 M 16,17 L 16.1,17");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.6;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Camadas / Layers (Alternativa para repositório)
        public static UIElement CreateLayersIcon(Brush strokeBrush, double size = 12)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 12,2 L 2,7 L 12,12 L 22,7 Z M 2,12 L 12,17 L 22,12 M 2,17 L 12,22 L 22,17");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.6;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Icone de Cubo / Modulo (RPOCustom)
        public static UIElement CreateCubeIcon(Brush strokeBrush, double size = 12)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 12,2 L 21,7 L 21,17 L 12,22 L 3,17 L 3,7 Z M 12,2 L 12,12 M 21,7 L 12,12 L 3,7 M 12,12 L 12,22");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 1.6;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        public static Button CreateRpoPureIconButton(UIElement icon, bool isActive)
        {
            Button btn = new Button();
            btn.Height = 26;
            btn.Padding = new Thickness(0);
            btn.Cursor = Cursors.Hand;
            btn.Content = icon;
            ApplyRpoButtonStyle(btn, isActive);
            return btn;
        }

        // Botao de icone para D-1 e RPOCustom (nao e switch; outline cinza quando inativo, verde quando ativo)
        public static Button CreateRpoIconButton(UIElement icon, string text, bool isActive)
        {
            Button btn = new Button();
            btn.Height = 24;
            btn.Padding = new Thickness(8, 2, 8, 2);
            btn.Cursor = Cursors.Hand;
            btn.Margin = new Thickness(0, 0, 8, 0);

            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.VerticalAlignment = VerticalAlignment.Center;
            sp.HorizontalAlignment = HorizontalAlignment.Center;

            FrameworkElement fe = icon as FrameworkElement;
            if (fe != null)
            {
                fe.Margin = new Thickness(0, 0, 5, 0);
                fe.VerticalAlignment = VerticalAlignment.Center;
            }
            if (icon != null)
                sp.Children.Add(icon);

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 11;
            tb.FontWeight = FontWeights.Bold;
            tb.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(tb);

            btn.Content = sp;
            ApplyRpoButtonStyle(btn, isActive);
            return btn;
        }

        public static void ApplyRpoButtonStyle(Button btn, bool isActive)
        {
            Brush bg = isActive ? BrushFromHex("#065F46") : BrushFromHex(NeutralBtnHex);
            Brush border = isActive ? BrushFromHex("#10B981") : BrushFromHex("#475569");
            Brush fg = isActive ? Brushes.White : BrushFromHex("#94A3B8");

            btn.Background = bg;
            btn.Foreground = fg;
            btn.BorderBrush = border;
            btn.BorderThickness = new Thickness(1);

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "bd";
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            FrameworkElementFactory contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);

            tpl.VisualTree = borderFactory;

            Trigger hoverTrigger = new Trigger();
            hoverTrigger.Property = UIElement.IsMouseOverProperty;
            hoverTrigger.Value = true;
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, isActive ? BrushFromHex("#047857") : BrushFromHex(NeutralBtnHoverHex), "bd"));
            tpl.Triggers.Add(hoverTrigger);

            btn.Template = tpl;

            StackPanel sp = btn.Content as StackPanel;
            if (sp != null)
            {
                foreach (UIElement child in sp.Children)
                {
                    TextBlock childTb = child as TextBlock;
                    if (childTb != null)
                    {
                        childTb.Foreground = fg;
                    }
                    else
                    {
                        System.Windows.Shapes.Path path = child as System.Windows.Shapes.Path;
                        if (path != null)
                        {
                            if (path.Stroke != null && path.Stroke != Brushes.Transparent) path.Stroke = fg;
                            if (path.Fill != null && path.Fill != Brushes.Transparent) path.Fill = fg;
                        }
                    }
                }
            }
            else
            {
                System.Windows.Shapes.Path singlePath = btn.Content as System.Windows.Shapes.Path;
                if (singlePath != null)
                {
                    if (singlePath.Stroke != null && singlePath.Stroke != Brushes.Transparent) singlePath.Stroke = fg;
                    if (singlePath.Fill != null && singlePath.Fill != Brushes.Transparent) singlePath.Fill = fg;
                }
                Canvas canvas = btn.Content as Canvas;
                if (canvas != null)
                {
                    foreach (UIElement c in canvas.Children)
                    {
                        System.Windows.Shapes.Path p = c as System.Windows.Shapes.Path;
                        if (p != null)
                        {
                            if (p.Stroke != null && p.Stroke != Brushes.Transparent) p.Stroke = fg;
                            if (p.Fill != null && p.Fill != Brushes.Transparent) p.Fill = fg;
                        }
                    }
                }
            }
        }

        public static Button CreateWindowButton(object content, string hoverHex)
        {
            Button btn = new Button();
            btn.Content = content;
            btn.Foreground = TextSecondary;
            btn.Background = Brushes.Transparent;
            btn.Width = 34;
            btn.Height = 30;
            btn.FontSize = 12;
            btn.Cursor = Cursors.Hand;
            btn.Margin = new Thickness(4, 0, 0, 0);

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "bd";
            borderFactory.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));

            FrameworkElementFactory contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);

            tpl.VisualTree = borderFactory;

            Trigger hoverTrigger = new Trigger();
            hoverTrigger.Property = UIElement.IsMouseOverProperty;
            hoverTrigger.Value = true;
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, BrushFromHex(hoverHex), "bd"));
            hoverTrigger.Setters.Add(new Setter(Button.ForegroundProperty, Brushes.White));
            tpl.Triggers.Add(hoverTrigger);

            btn.Template = tpl;
            return btn;
        }

        public static UIElement CreateGridSquareIcon(Brush strokeBrush, double size = 16)
        {
            Canvas canvas = new Canvas();
            canvas.Width = size;
            canvas.Height = size;

            // 4 quadrados com contorno (2x2)
            double s = (size - 3) / 2.0;
            double p1 = 0;
            double p2 = s + 3;

            canvas.Children.Add(new System.Windows.Shapes.Rectangle { Width = s, Height = s, Stroke = strokeBrush, StrokeThickness = 1.6, Margin = new Thickness(p1, p1, 0, 0) });
            canvas.Children.Add(new System.Windows.Shapes.Rectangle { Width = s, Height = s, Stroke = strokeBrush, StrokeThickness = 1.6, Margin = new Thickness(p2, p1, 0, 0) });
            canvas.Children.Add(new System.Windows.Shapes.Rectangle { Width = s, Height = s, Stroke = strokeBrush, StrokeThickness = 1.6, Margin = new Thickness(p1, p2, 0, 0) });
            canvas.Children.Add(new System.Windows.Shapes.Rectangle { Width = s, Height = s, Stroke = strokeBrush, StrokeThickness = 1.6, Margin = new Thickness(p2, p2, 0, 0) });

            return canvas;
        }

        public static UIElement CreateListBarsIcon(Brush strokeBrush, double size = 16)
        {
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path();
            icon.Data = Geometry.Parse("M 2,4 L 14,4 M 2,8 L 14,8 M 2,12 L 14,12");
            icon.Stroke = strokeBrush;
            icon.StrokeThickness = 2.0;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.Width = size;
            icon.Height = size;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            return icon;
        }

        // Toggle segmentado Grid vs Lista conforme anexo do usuario
        public static Border CreateViewModeSegmentedToggle(bool initialCardsMode, Action<bool> onToggle)
        {
            Border outer = new Border();
            outer.Height = 32;
            outer.Background = BrushFromHex("#0F172A");
            outer.BorderBrush = BrushFromHex("#334155");
            outer.BorderThickness = new Thickness(1);
            outer.CornerRadius = new CornerRadius(7);
            outer.Padding = new Thickness(2);
            outer.VerticalAlignment = VerticalAlignment.Center;

            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;

            Border btnGrid = new Border();
            btnGrid.Width = 28;
            btnGrid.Height = 26;
            btnGrid.CornerRadius = new CornerRadius(5);
            btnGrid.Cursor = Cursors.Hand;
            btnGrid.ToolTip = "Visualização em Cards (Grade)";

            Border btnList = new Border();
            btnList.Width = 28;
            btnList.Height = 26;
            btnList.CornerRadius = new CornerRadius(5);
            btnList.Cursor = Cursors.Hand;
            btnList.ToolTip = "Visualização em Linhas";

            Action<bool> updateVisual = delegate(bool cards)
            {
                btnGrid.Background = cards ? BrushFromHex(PrimaryBlueHex) : Brushes.Transparent;
                btnGrid.Child = CreateGridSquareIcon(cards ? Brushes.White : BrushFromHex("#94A3B8"), 14);

                btnList.Background = !cards ? BrushFromHex(PrimaryBlueHex) : Brushes.Transparent;
                btnList.Child = CreateListBarsIcon(!cards ? Brushes.White : BrushFromHex("#94A3B8"), 14);
            };

            bool currentCards = initialCardsMode;
            updateVisual(currentCards);

            btnGrid.MouseLeftButtonUp += delegate
            {
                if (!currentCards)
                {
                    currentCards = true;
                    updateVisual(currentCards);
                    if (onToggle != null) onToggle(true);
                }
            };

            btnList.MouseLeftButtonUp += delegate
            {
                if (currentCards)
                {
                    currentCards = false;
                    updateVisual(currentCards);
                    if (onToggle != null) onToggle(false);
                }
            };

            sp.Children.Add(btnGrid);
            sp.Children.Add(btnList);
            outer.Child = sp;

            return outer;
        }

        public static UIElement CreateExchangeIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 3,6 L 14,6 M 11,3 L 14,6 L 11,9 M 13,12 L 2,12 M 5,9 L 2,12 L 5,15");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.6;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        public static UIElement CreateSourcesListIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 4,2 L 12,2 L 16,6 L 16,18 L 4,18 Z M 12,2 L 12,6 L 16,6 M 7,10 L 13,10 M 7,13 L 13,13 M 7,16 L 11,16");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.4;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        public static UIElement CreateDownloadIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 3,14 L 3,16 C 3,16.5 3.5,17 4,17 L 16,17 C 16.5,17 17,16.5 17,16 L 17,14 M 10,3 L 10,13 M 6,9 L 10,13 L 14,9");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.6;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Auto-Scroll / Seguir Log (Chevrons duplos para baixo)
        public static UIElement CreateScrollIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 7,6 L 12,11 L 17,6 M 7,13 L 12,18 L 17,13");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.8;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Substituir D-1 (Calendario com seta de substituicao/download)
        public static UIElement CreateD1ReplaceIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 4,4 L 16,4 C 17,4 17.5,4.5 17.5,5.5 L 17.5,16.5 C 17.5,17.5 17,18 16,18 L 4,18 C 3,18 2.5,17.5 2.5,16.5 L 2.5,5.5 C 2.5,4.5 3,4 4,4 Z M 6.5,2 L 6.5,5.5 M 13.5,2 L 13.5,5.5 M 2.5,8 L 17.5,8 M 10,10.5 L 10,15.5 M 7.5,13 L 10,15.5 L 12.5,13");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.5;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Atualizar dbapi (Cilindro de banco de dados / cliente DB)
        public static UIElement CreateDbApiIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 4,5 A 6,2.5 0 1,0 16,5 A 6,2.5 0 1,0 4,5 Z M 4,5 L 4,15 A 6,2.5 0 0,0 16,15 L 16,5 M 4,10 A 6,2.5 0 0,0 16,10");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.5;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Trocar / Atualizar Binario (Microchip / executavel)
        public static UIElement CreateBinaryChipIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 6,6 L 14,6 L 14,14 L 6,14 Z M 8.5,8.5 L 11.5,8.5 L 11.5,11.5 L 8.5,11.5 Z M 8,3 L 8,6 M 12,3 L 12,6 M 8,14 L 8,17 M 12,14 L 12,17 M 3,8 L 6,8 M 3,12 L 6,12 M 14,8 L 17,8 M 14,12 L 17,12");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.5;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Abrir no Explorer (Pasta aberta em contorno)
        public static UIElement CreateOpenExplorerIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 2,6 C 2,5 2.8,4 4,4 L 8,4 L 10,6 L 16,6 C 17,6 17.5,6.8 17.5,7.8 L 17.5,9 M 2,6 L 2,16 C 2,17 2.8,17.5 4,17.5 L 15.5,17.5 C 16.5,17.5 17.2,16.8 17.5,15.8 L 19,10.5 C 19.2,9.7 18.6,9 17.8,9 L 5.2,9 C 4.3,9 3.6,9.6 3.4,10.4 L 2,16");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.5;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Sincronizar TDS-VSCode (Codigo < /> )
        public static UIElement CreateVsCodeSyncIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 7,6 L 2,10 L 7,14 M 13,6 L 18,10 L 13,14 M 11.5,4 L 8.5,16");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.6;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Diff Visual de INI (Colunas lado a lado)
        public static UIElement CreateDiffIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 3,3 L 9,3 L 9,17 L 3,17 Z M 11,3 L 17,3 L 17,17 L 11,17 Z M 5,7 L 7,7 M 5,10 L 7,10 M 13,7 L 15,7 M 13,13 L 15,13");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.4;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Clonar Ambiente (Duas camadas / duplicar com +)
        public static UIElement CreateCloneIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 6,6 L 16,6 L 16,16 L 6,16 Z M 3,13 L 3,3 L 13,3 M 11,9 L 11,13 M 9,11 L 13,11");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.5;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Fixar / Favorito (Pin / Estrela)
        public static UIElement CreatePinIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 10,2 L 12.4,7 L 18,7.7 L 13.9,11.6 L 14.9,17.2 L 10,14.5 L 5.1,17.2 L 6.1,11.6 L 2,7.7 L 7.6,7 Z");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.5;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Tags / Etiqueta
        public static UIElement CreateTagIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 3,10 L 3,3 L 10,3 L 17,10 L 10,17 Z M 6.5,6.5 A 1,1 0 1,0 6.51,6.5");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.5;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Chave / License Server
        public static UIElement CreateKeyIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 7,11 A 4,4 0 1,1 11,7 L 17,13 L 17,16 L 14,16 L 14,14 L 12,14 L 10,12");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.5;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Restaurar Historico (Relogio com seta para tras)
        public static UIElement CreateHistoryRestoreIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 4,10 A 6,6 0 1,0 6,5.5 M 4,5 L 4,9 L 8,9 M 10,7 L 10,10.5 L 12.5,12");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.5;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        // Icone de Truncar / Limpar Log (Lixeira / limpeza)
        public static UIElement CreateBroomIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 4,6 L 16,6 M 7,6 L 7,4 L 13,4 L 13,6 M 6,6 L 6.8,16.5 L 13.2,16.5 L 14,6 M 9,9 L 9,14 M 11,9 L 11,14");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.4;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        public static ContextMenu CreateDarkContextMenu()
        {
            ContextMenu cm = new ContextMenu();
            cm.Background = BrushFromHex("#0F172A");
            cm.BorderBrush = BorderSubtle;
            cm.BorderThickness = new Thickness(1);
            cm.Foreground = TextPrimary;
            cm.Padding = new Thickness(4);
            return cm;
        }

        public static MenuItem CreateDarkMenuItem(string headerText, UIElement icon, RoutedEventHandler onClick)
        {
            MenuItem mi = new MenuItem();
            mi.Background = Brushes.Transparent;
            mi.Foreground = TextPrimary;
            mi.Padding = new Thickness(8, 6, 12, 6);
            mi.Margin = new Thickness(0, 1, 0, 1);
            mi.Cursor = Cursors.Hand;
            if (onClick != null) mi.Click += onClick;

            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.VerticalAlignment = VerticalAlignment.Center;

            if (icon != null)
            {
                FrameworkElement fe = icon as FrameworkElement;
                if (fe != null) fe.Margin = new Thickness(0, 0, 8, 0);
                sp.Children.Add(icon);
            }

            TextBlock txt = new TextBlock();
            txt.Text = headerText;
            txt.Foreground = TextPrimary;
            txt.FontSize = 12;
            txt.FontWeight = FontWeights.Normal;
            txt.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(txt);

            mi.Header = sp;
            mi.Icon = null;
            return mi;
        }

        public static UIElement CreateVsCodeServerIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 8,6 L 3,12 L 8,18 M 16,6 L 21,12 L 16,18 M 13.5,4 L 10.5,20");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.8;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        public static UIElement CreateVsCodeDebugIcon(Brush strokeBrush, double size = 14)
        {
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
            path.Data = Geometry.Parse("M 8,9 A 4,4 0 0 1 16,9 L 16,15 A 4,4 0 0 1 8,15 Z M 10,6 L 8,3 M 14,6 L 16,3 M 4,10 L 8,10 M 16,10 L 20,10 M 4,14 L 8,14 M 16,14 L 20,14 M 12,9 L 12,18");
            path.Stroke = strokeBrush;
            path.StrokeThickness = 1.6;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Width = size;
            path.Height = size;
            path.Stretch = Stretch.Uniform;
            path.VerticalAlignment = VerticalAlignment.Center;
            path.HorizontalAlignment = HorizontalAlignment.Center;
            return path;
        }

        public static StackPanel CreateStandardWindowControlButtons(Window win, Action onClose = null)
        {
            StackPanel btns = new StackPanel();
            btns.Orientation = Orientation.Horizontal;
            btns.VerticalAlignment = VerticalAlignment.Center;

            Button btnMin = CreateWindowButton("—", NeutralBtnHoverHex);
            btnMin.ToolTip = "Minimizar";
            btnMin.Click += delegate
            {
                if (win != null) win.WindowState = WindowState.Minimized;
            };

            Button btnMax = CreateWindowButton(
                CreateWindowStateGlyph(win != null && win.WindowState == WindowState.Maximized, TextSecondary),
                NeutralBtnHoverHex);
            btnMax.ToolTip = (win != null && win.WindowState == WindowState.Maximized) ? "Restaurar tamanho" : "Maximizar";
            btnMax.Click += delegate
            {
                if (win == null) return;
                if (win.ResizeMode == ResizeMode.NoResize)
                    win.ResizeMode = ResizeMode.CanResize;
                win.WindowState = (win.WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
                btnMax.Content = CreateWindowStateGlyph(win.WindowState == WindowState.Maximized, TextSecondary);
                btnMax.ToolTip = win.WindowState == WindowState.Maximized ? "Restaurar tamanho" : "Maximizar";
            };

            if (win != null)
            {
                win.StateChanged += delegate
                {
                    bool isMax = (win.WindowState == WindowState.Maximized);
                    ApplyWindowChromeState(win, isMax);
                    btnMax.Content = CreateWindowStateGlyph(isMax, TextSecondary);
                    btnMax.ToolTip = isMax ? "Restaurar tamanho" : "Maximizar";
                };
            }

            Button btnClose = CreateWindowButton("✕", "#DC2626");
            btnClose.ToolTip = "Fechar";
            btnClose.Click += delegate
            {
                if (onClose != null)
                    onClose();
                else if (win != null)
                    win.Close();
            };

            btns.Children.Add(btnMin);
            btns.Children.Add(btnMax);
            btns.Children.Add(btnClose);
            return btns;
        }

        public static Border WrapWithStandardModalChrome(Window win, string titleText, UIElement bodyContent, UIElement leftIcon = null, Action onClose = null)
        {
            if (win != null)
            {
                win.WindowStyle = WindowStyle.None;
                win.AllowsTransparency = false;
                win.Background = BgWindow;
                win.UseLayoutRounding = true;
                win.SnapsToDevicePixels = true;
                if (win.ResizeMode == ResizeMode.NoResize)
                    win.ResizeMode = ResizeMode.CanResize;
                ApplyWindowChromeState(win, win.WindowState == WindowState.Maximized);
                win.SourceInitialized += delegate
                {
                    try
                    {
                        IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
                        System.Windows.Interop.HwndSource src = System.Windows.Interop.HwndSource.FromHwnd(hwnd);
                        if (src != null)
                            src.AddHook(NativeWin32.MultiMonitorWndProc);
                    }
                    catch { }
                };
            }

            Border shell = new Border();
            shell.Background = BgWindow;
            shell.BorderBrush = BorderSubtle;
            shell.BorderThickness = new Thickness(1);
            shell.CornerRadius = new CornerRadius(12);

            if (win != null)
            {
                win.StateChanged += delegate
                {
                    bool isMax = (win.WindowState == WindowState.Maximized);
                    shell.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(12);
                    shell.BorderThickness = isMax ? new Thickness(0) : new Thickness(1);
                };
            }

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border header = new Border();
            header.Background = BgHeader;
            header.BorderBrush = BorderSubtle;
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(16, 10, 12, 10);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                DependencyObject dep = e.OriginalSource as DependencyObject;
                while (dep != null && dep != header)
                {
                    if (dep is Button || dep is TextBox) return;
                    dep = VisualTreeHelper.GetParent(dep);
                }
                if (e.ClickCount == 2 && win != null)
                {
                    win.WindowState = (win.WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
                    e.Handled = true;
                    return;
                }
                if (e.ClickCount == 1 && win != null)
                {
                    try { win.DragMove(); } catch { }
                }
            };

            DockPanel dock = new DockPanel();
            StackPanel winBtns = CreateStandardWindowControlButtons(win, onClose);
            DockPanel.SetDock(winBtns, Dock.Right);
            dock.Children.Add(winBtns);

            StackPanel titleStack = new StackPanel();
            titleStack.Orientation = Orientation.Horizontal;
            titleStack.VerticalAlignment = VerticalAlignment.Center;
            if (leftIcon != null)
            {
                FrameworkElement fe = leftIcon as FrameworkElement;
                if (fe != null) fe.Margin = new Thickness(0, 0, 9, 0);
                titleStack.Children.Add(leftIcon);
            }
            TextBlock lblTitle = new TextBlock();
            lblTitle.Text = titleText ?? "TOTVSHub";
            lblTitle.Foreground = TextPrimary;
            lblTitle.FontSize = 14.5;
            lblTitle.FontWeight = FontWeights.Bold;
            lblTitle.VerticalAlignment = VerticalAlignment.Center;
            lblTitle.TextTrimming = TextTrimming.CharacterEllipsis;
            titleStack.Children.Add(lblTitle);

            dock.Children.Add(titleStack);
            header.Child = dock;

            Grid.SetRow(header, 0);
            root.Children.Add(header);

            if (bodyContent != null)
            {
                Grid.SetRow(bodyContent, 1);
                root.Children.Add(bodyContent);
            }

            shell.Child = root;
            return shell;
        }

    }
}