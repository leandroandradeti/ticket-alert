namespace TicketAlert;

partial class LoginForm
{
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        surface = new Panel();
        title = new Label();
        subtitle = new Label();
        loginLabel = new Label();
        _txtLogin = new TextBox();
        passwordLabel = new Label();
        _txtPassword = new TextBox();
        _rememberUserCheckBox = new CheckBox();
        _rememberPasswordCheckBox = new CheckBox();
        _showPasswordCheckBox = new CheckBox();
        _statusLabel = new Label();
        _btnLogin = new Button();
        surface.SuspendLayout();
        SuspendLayout();
        // 
        // surface
        // 
        surface.BackColor = Color.White;
        surface.Controls.Add(title);
        surface.Controls.Add(subtitle);
        surface.Controls.Add(loginLabel);
        surface.Controls.Add(_txtLogin);
        surface.Controls.Add(passwordLabel);
        surface.Controls.Add(_txtPassword);
        surface.Controls.Add(_rememberUserCheckBox);
        surface.Controls.Add(_rememberPasswordCheckBox);
        surface.Controls.Add(_showPasswordCheckBox);
        surface.Controls.Add(_statusLabel);
        surface.Controls.Add(_btnLogin);
        surface.Dock = DockStyle.Fill;
        surface.Location = new Point(0, 0);
        surface.Name = "surface";
        surface.Padding = new Padding(22);
        surface.Size = new Size(400, 390);
        surface.TabIndex = 0;
        // 
        // title
        // 
        title.AutoSize = true;
        title.Font = new Font("Segoe UI", 19F, FontStyle.Bold);
        title.ForeColor = Color.FromArgb(28, 28, 30);
        title.Location = new Point(22, 20);
        title.Name = "title";
        title.Size = new Size(249, 36);
        title.TabIndex = 0;
        title.Text = "IT Support Monitor";
        // 
        // subtitle
        // 
        subtitle.AutoSize = true;
        subtitle.Font = new Font("Segoe UI", 9F);
        subtitle.ForeColor = Color.FromArgb(110, 110, 115);
        subtitle.Location = new Point(24, 58);
        subtitle.Name = "subtitle";
        subtitle.Size = new Size(283, 15);
        subtitle.TabIndex = 1;
        subtitle.Text = "Monitoramento de chamados abertos e atualizações";
        // 
        // loginLabel
        // 
        loginLabel.AutoSize = true;
        loginLabel.Font = new Font("Segoe UI", 9F);
        loginLabel.ForeColor = Color.FromArgb(28, 28, 30);
        loginLabel.Location = new Point(24, 100);
        loginLabel.Name = "loginLabel";
        loginLabel.Size = new Size(47, 15);
        loginLabel.TabIndex = 2;
        loginLabel.Text = "Usuário";
        // 
        // _txtLogin
        // 
        _txtLogin.BorderStyle = BorderStyle.None;
        _txtLogin.Font = new Font("Segoe UI", 10F);
        _txtLogin.Location = new Point(24, 122);
        _txtLogin.Name = "_txtLogin";
        _txtLogin.Size = new Size(298, 18);
        _txtLogin.TabIndex = 3;
        // 
        // passwordLabel
        // 
        passwordLabel.AutoSize = true;
        passwordLabel.Font = new Font("Segoe UI", 9F);
        passwordLabel.ForeColor = Color.FromArgb(28, 28, 30);
        passwordLabel.Location = new Point(24, 164);
        passwordLabel.Name = "passwordLabel";
        passwordLabel.Size = new Size(39, 15);
        passwordLabel.TabIndex = 4;
        passwordLabel.Text = "Senha";
        // 
        // _txtPassword
        // 
        _txtPassword.BorderStyle = BorderStyle.None;
        _txtPassword.Font = new Font("Segoe UI", 10F);
        _txtPassword.Location = new Point(24, 186);
        _txtPassword.Name = "_txtPassword";
        _txtPassword.PasswordChar = '*';
        _txtPassword.Size = new Size(298, 18);
        _txtPassword.TabIndex = 5;
        // 
        // _rememberUserCheckBox
        // 
        _rememberUserCheckBox.AutoSize = true;
        _rememberUserCheckBox.Checked = true;
        _rememberUserCheckBox.CheckState = CheckState.Checked;
        _rememberUserCheckBox.Font = new Font("Segoe UI", 8.5F);
        _rememberUserCheckBox.ForeColor = Color.FromArgb(80, 80, 85);
        _rememberUserCheckBox.Location = new Point(24, 226);
        _rememberUserCheckBox.Name = "_rememberUserCheckBox";
        _rememberUserCheckBox.Size = new Size(112, 19);
        _rememberUserCheckBox.TabIndex = 6;
        _rememberUserCheckBox.Text = "Lembrar usuário";
        // 
        // _rememberPasswordCheckBox
        // 
        _rememberPasswordCheckBox.AutoSize = true;
        _rememberPasswordCheckBox.Font = new Font("Segoe UI", 8.5F);
        _rememberPasswordCheckBox.ForeColor = Color.FromArgb(80, 80, 85);
        _rememberPasswordCheckBox.Location = new Point(145, 226);
        _rememberPasswordCheckBox.Name = "_rememberPasswordCheckBox";
        _rememberPasswordCheckBox.Size = new Size(104, 19);
        _rememberPasswordCheckBox.TabIndex = 7;
        _rememberPasswordCheckBox.Text = "Lembrar senha";
        // 
        // _showPasswordCheckBox
        // 
        _showPasswordCheckBox.AutoSize = true;
        _showPasswordCheckBox.Font = new Font("Segoe UI", 8.5F);
        _showPasswordCheckBox.ForeColor = Color.FromArgb(80, 80, 85);
        _showPasswordCheckBox.Location = new Point(265, 226);
        _showPasswordCheckBox.Name = "_showPasswordCheckBox";
        _showPasswordCheckBox.Size = new Size(101, 19);
        _showPasswordCheckBox.TabIndex = 8;
        _showPasswordCheckBox.Text = "Mostrar senha";
        // _statusLabel
        // 
        _statusLabel.AutoSize = true;
        _statusLabel.Font = new Font("Segoe UI", 8.5F);
        _statusLabel.ForeColor = Color.FromArgb(255, 59, 48);
        _statusLabel.Location = new Point(24, 252);
        _statusLabel.MaximumSize = new Size(298, 0);
        _statusLabel.Name = "_statusLabel";
        _statusLabel.Size = new Size(0, 15);
        _statusLabel.TabIndex = 10;
        // 
        // _btnLogin
        // 
        _btnLogin.BackColor = Color.FromArgb(0, 122, 255);
        _btnLogin.FlatStyle = FlatStyle.Flat;
        _btnLogin.Font = new Font("Segoe UI", 9F);
        _btnLogin.ForeColor = Color.White;
        _btnLogin.Location = new Point(24, 316);
        _btnLogin.Name = "_btnLogin";
        _btnLogin.Size = new Size(298, 38);
        _btnLogin.TabIndex = 11;
        _btnLogin.Text = "Entrar";
        _btnLogin.UseVisualStyleBackColor = false;
        _btnLogin.Click += _btnLogin_Click;
        // 
        // LoginForm
        // 
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(400, 390);
        Controls.Add(surface);
        Name = "LoginForm";
        Text = "LoginForm";
        surface.ResumeLayout(false);
        surface.PerformLayout();
        ResumeLayout(false);
    }

    #endregion
}
