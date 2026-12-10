using uwu_auth.Model;
using HashPasswords;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace uwu_auth
{
    public partial class MainWindow : Window
    {
        private int failedAttempts = 0;
        private const int MaxAttemptsBeforeCaptcha = 3;
        private string currentCaptcha = "";
        private bool isCaptchaPassed = false;
        private static Random rnd = new Random();

        private int blockSeconds = 10;
        private bool isBlocked = false;
        private int secondsLeft;
        private DispatcherTimer blockTimer;
        private int failedCaptchaAttempts = 0;
        private const int MaxCaptchaFailures = 3;

        public MainWindow()
        {
            InitializeComponent();
            GenerateCaptcha();

            blockTimer = new DispatcherTimer();
            blockTimer.Interval = TimeSpan.FromSeconds(1);
            blockTimer.Tick += BlockTimer_Tick;

            RestoreBlockFromDb();
            UpdateCaptchaAttemptsText();
        }

        private void RestoreBlockFromDb()
        {
            try
            {
                using (var db = new MiningMetallurgicalPlantEntities1())
                {
                    var lastBlock = db.UserActivityLog
                        .Where(l => l.EventType == "BLOCK_CAPTCHA")
                        .OrderByDescending(l => l.LogID)
                        .FirstOrDefault();

                    if (lastBlock == null || lastBlock.BlockDuration == null || lastBlock.BlockDuration <= 0)
                        return;

                    TimeSpan elapsed = DateTime.Now - lastBlock.CreatedAt;
                    int remaining = lastBlock.BlockDuration.Value - (int)elapsed.TotalSeconds;

                    if (remaining > 0)
                    {
                        secondsLeft = remaining;
                        blockSeconds = lastBlock.BlockDuration.Value;
                        isBlocked = true;

                        VerifyCaptchaButton.IsEnabled = false;
                        RefreshCaptchaButton.IsEnabled = false;

                        BlockTimerTextBlock.Text = $"Блокировка: {secondsLeft} сек.";
                        BlockTimerTextBlock.Visibility = Visibility.Visible;

                        blockTimer.Start();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось проверить блокировку: {ex.Message}");
            }
        }

        private void GenerateCaptcha()
        {
            string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            char[] captcha = new char[5];
            for (int i = 0; i < 5; i++)
            {
                captcha[i] = chars[rnd.Next(chars.Length)];
            }
            currentCaptcha = new string(captcha);
            CaptchaTextBlock.Text = currentCaptcha;
        }

        private void RefreshCaptcha_Click(object sender, RoutedEventArgs e)
        {
            if (isBlocked) return;
            GenerateCaptcha();
            CaptchaTextBox.Clear();
        }

        private void VerifyCaptcha_Click(object sender, RoutedEventArgs e)
        {
            if (isBlocked)
            {
                MessageBox.Show($"Подождите {secondsLeft} сек. — блокировка за неверный ввод капчи.");
                return;
            }

            if (string.IsNullOrWhiteSpace(CaptchaTextBox.Text) ||
                CaptchaTextBox.Text.Trim().ToUpper() != currentCaptcha.ToUpper())
            {
                failedCaptchaAttempts++;
                UpdateCaptchaAttemptsText();

                if (failedCaptchaAttempts >= MaxCaptchaFailures)
                {
                    LogToDb(null, LoginTextBox.Text.Trim(), "BLOCK_CAPTCHA",
                        $"Трижды неверный ввод капчи", blockSeconds);

                    MessageBox.Show($"Блокировка на {blockSeconds} сек.");
                    StartBlock();

                    blockSeconds += 5;
                    failedCaptchaAttempts = 0;
                    UpdateCaptchaAttemptsText();
                }

                GenerateCaptcha();
                CaptchaTextBox.Clear();
                return;
            }

            CaptchaPanel.Visibility = Visibility.Collapsed;
            CaptchaTextBox.Clear();
            isCaptchaPassed = true;
            failedCaptchaAttempts = 0;
            UpdateCaptchaAttemptsText();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            string login = LoginTextBox.Text.Trim();
            string password = GetCurrentPassword();
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Заполните логин и пароль.");
                return;
            }
            if (isBlocked)
            {
                MessageBox.Show($"Подождите {secondsLeft} сек. — идёт блокировка.");
                return;
            }
            string hashedPassword = PasswordHasher.GetHash(password).ToUpper();
            try
            {
                using (var db = new MiningMetallurgicalPlantEntities1())
                {
                    if (db.User.Any(u => u.Login == login))
                    {
                        MessageBox.Show("Пользователь с таким логином уже существует.");
                        return;
                    }
                    var newUser = new User
                    {
                        Login = login,
                        PasswordHash = hashedPassword
                    };
                    db.User.Add(newUser);
                    db.SaveChanges();
                }
                MessageBox.Show("Регистрация прошла успешно!");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при работе с БД: {ex.Message}");
            }
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            string login = LoginTextBox.Text.Trim();
            string password = GetCurrentPassword();
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Заполните логин и пароль.");
                return;
            }
            if (isBlocked)
            {
                MessageBox.Show($"Подождите {secondsLeft} сек. — идёт блокировка.");
                return;
            }
            if (CaptchaPanel.Visibility == Visibility.Visible && !isCaptchaPassed)
            {
                MessageBox.Show("Сначала подтвердите капчу!");
                return;
            }
            string inputHash = PasswordHasher.GetHash(password).ToUpper();
            try
            {
                using (var db = new MiningMetallurgicalPlantEntities1())
                {
                    var user = db.User.FirstOrDefault(u => u.Login == login);
                    if (user != null && user.PasswordHash == inputHash)
                    {
                        LogToDb(user.UserID, user.Login, "LOGIN_SUCCESS", "Успешный вход");

                        failedAttempts = 0;
                        blockSeconds = 10;
                        isBlocked = false;
                        isCaptchaPassed = false;
                        failedCaptchaAttempts = 0;
                        CaptchaPanel.Visibility = Visibility.Collapsed;
                        UpdateCaptchaAttemptsText();

                        UserPage userPage = new UserPage(user.Login);
                        userPage.Show();
                        this.Close();
                    }
                    else
                    {
                        MessageBox.Show("Неверный логин или пароль.");
                        LogToDb(user?.UserID, login, "LOGIN_FAILED", "Неверный логин или пароль");
                        HandleFailedAttempt();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при работе с БД: {ex.Message}");
            }
        }

        private void HandleFailedAttempt()
        {
            failedAttempts++;
            if (failedAttempts >= MaxAttemptsBeforeCaptcha)
            {
                MessageBox.Show("Слишком много неудачных попыток. Пройдите капчу.");
                CaptchaPanel.Visibility = Visibility.Visible;
                isCaptchaPassed = false;
                GenerateCaptcha();
                PasswordInput.Clear();
                PasswordRevealed.Clear();
            }
        }

        private void StartBlock()
        {
            isBlocked = true;
            secondsLeft = blockSeconds;
            VerifyCaptchaButton.IsEnabled = false;
            RefreshCaptchaButton.IsEnabled = false;
            BlockTimerTextBlock.Text = $"Блокировка: {secondsLeft} сек.";
            BlockTimerTextBlock.Visibility = Visibility.Visible;
            blockTimer.Start();
        }

        private void BlockTimer_Tick(object sender, EventArgs e)
        {
            secondsLeft--;
            if (secondsLeft <= 0)
            {
                blockTimer.Stop();
                isBlocked = false;
                VerifyCaptchaButton.IsEnabled = true;
                RefreshCaptchaButton.IsEnabled = true;
                BlockTimerTextBlock.Visibility = Visibility.Collapsed;
            }
            else
            {
                BlockTimerTextBlock.Text = $"Блокировка: {secondsLeft} сек.";
            }
        }

        // ИСПОЛЬЗУЕМ EF ВМЕСТО EXECUTESQLCOMMAND
        private void LogToDb(int? userId, string login, string eventType, string reason, int? blockDuration = null)
        {
            try
            {
                using (var db = new MiningMetallurgicalPlantEntities1())
                {
                    var log = new UserActivityLog
                    {
                        UserID = userId,
                        Login = string.IsNullOrEmpty(login) ? null : login,
                        EventType = eventType,
                        Reason = reason,
                        BlockDuration = blockDuration,
                        CreatedAt = DateTime.Now
                    };

                    db.UserActivityLog.Add(log);
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось записать журнал: {ex.Message}");
            }
        }

        private void UpdateCaptchaAttemptsText()
        {
            AttemptsTextBlock.Text = $"Провалено капч: {failedCaptchaAttempts}/{MaxCaptchaFailures}";
        }

        private void ShowPassword_Changed(object sender, RoutedEventArgs e)
        {
            if (ShowPasswordCheckBox.IsChecked == true)
            {
                PasswordRevealed.Text = PasswordInput.Password;
                PasswordInput.Visibility = Visibility.Collapsed;
                PasswordRevealed.Visibility = Visibility.Visible;
            }
            else
            {
                PasswordInput.Password = PasswordRevealed.Text;
                PasswordRevealed.Visibility = Visibility.Collapsed;
                PasswordInput.Visibility = Visibility.Visible;
            }
        }

        private string GetCurrentPassword()
        {
            return ShowPasswordCheckBox.IsChecked == true
                ? PasswordRevealed.Text
                : PasswordInput.Password;
        }
    }
}