using uwu_auth.Model;
using HashPasswords;
using System;
using System.Data.Entity;
using System.Linq;
using System.Windows;

namespace uwu_auth
{
    public partial class MainWindow : Window
    {
        private int failedAttempts = 0;
        private const int MaxAttemptsBeforeCaptcha = 3;
        private string currentCaptcha = "";
        private bool isCaptchaPassed = false;

        public MainWindow()
        {
            InitializeComponent();
            GenerateCaptcha();
        }

        private void GenerateCaptcha()
        {
            string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            Random rnd = new Random();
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
            GenerateCaptcha();
            CaptchaTextBox.Clear();
        }

        private void VerifyCaptcha_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(CaptchaTextBox.Text) ||
                CaptchaTextBox.Text.Trim().ToUpper() != currentCaptcha.ToUpper())
            {
                MessageBox.Show("Неверный код капчи! Попробуйте еще раз.");
                GenerateCaptcha();
                CaptchaTextBox.Clear();
                return;
            }

            MessageBox.Show("Капча пройдена! Теперь введите пароль.");
            CaptchaPanel.Visibility = Visibility.Collapsed;
            PasswordInput.Clear();
            isCaptchaPassed = true;
            failedAttempts = 0;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            string login = LoginTextBox.Text.Trim();
            string password = PasswordInput.Password;

            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Заполните логин и пароль.");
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
                        PasswordHash = hashedPassword,
                        RoleID = 1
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
            string password = PasswordInput.Password;

            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Заполните логин и пароль.");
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
                        MessageBox.Show("Вход выполнен успешно!");
                        failedAttempts = 0;
                        isCaptchaPassed = false;
                        CaptchaPanel.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        MessageBox.Show("Неверный логин или пароль.");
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
                CaptchaTextBox.Clear();
                PasswordInput.Clear();
            }
        }
    }
}