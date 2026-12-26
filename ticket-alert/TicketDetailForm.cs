using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TicketAlert;

public sealed class TicketDetailForm : Form
{
    private static readonly string UiFontFamily = FontFamily.Families.Any(family => family.Name == "Segoe UI Variable Text")
        ? "Segoe UI Variable Text"
        : "Segoe UI";

    private static Font UiFont(float size, FontStyle style = FontStyle.Regular)
    {
        return new Font(UiFontFamily, size, style, GraphicsUnit.Point);
    }

    private static void ApplyRoundedSurface(Control control, int radius, Color borderColor)
    {
        void UpdateRegion(object? _, EventArgs __)
        {
            if (control.ClientSize.Width <= 0 || control.ClientSize.Height <= 0)
            {
                return;
            }

            using var path = CreateRoundedPath(new Rectangle(Point.Empty, control.ClientSize), radius);
            control.Region = new Region(path);
        }

        control.Resize += UpdateRegion;
        control.Paint += (_, eventArgs) =>
        {
            eventArgs.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = CreateRoundedPath(new Rectangle(0, 0, control.Width - 1, control.Height - 1), radius);
            using var pen = new Pen(borderColor, 1F);
            eventArgs.Graphics.DrawPath(pen, path);
        };
        UpdateRegion(null, EventArgs.Empty);
    }

    private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
    {
        var diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public TicketDetailForm(TicketItem ticket, UserProfile? userProfile)
    {
        Text = $"Chamado #{ticket.Id}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 520;
        Height = 420;
        BackColor = Color.FromArgb(242, 242, 247);

        var title = new Label
        {
            Text = $"#{ticket.Id} - {ticket.Title}",
            Font = UiFont(15F, FontStyle.Bold),
            ForeColor = Color.FromArgb(28, 28, 30),
            AutoSize = true,
            Location = new Point(24, 18),
            MaximumSize = new Size(450, 0)
        };

        var status = new Label
        {
            Text = $"Status: {GetStatusText(ticket.Status)}",
            Font = UiFont(10F),
            ForeColor = Color.FromArgb(28, 28, 30),
            AutoSize = true,
            Location = new Point(24, 70)
        };

        var priority = new Label
        {
            Text = $"Prioridade: {GetPriorityText(ticket.Priority)}",
            Font = UiFont(10F),
            ForeColor = Color.FromArgb(28, 28, 30),
            AutoSize = true,
            Location = new Point(24, 100)
        };

        var operatorName = new Label
        {
            Text = $"Operador: {(ticket.OperatorId > 0 ? $"ID {ticket.OperatorId}" : "-")}",
            Font = UiFont(10F),
            ForeColor = Color.FromArgb(75, 85, 99),
            AutoSize = true,
            Location = new Point(24, 130)
        };

        var responsibleName = new Label
        {
            Text = $"Responsável: {(ticket.ResponsibleId > 0 ? $"ID {ticket.ResponsibleId}" : "-")}",
            Font = UiFont(10F),
            ForeColor = Color.FromArgb(75, 85, 99),
            AutoSize = true,
            Location = new Point(24, 160)
        };

        var requesterName = new Label
        {
            Text = $"Solicitante: {(ticket.OpenedById > 0 ? $"ID {ticket.OpenedById}" : "-")}",
            Font = UiFont(10F),
            ForeColor = Color.FromArgb(75, 85, 99),
            AutoSize = true,
            Location = new Point(24, 190)
        };

        var createdAt = new Label
        {
            Text = $"Aberto em: {ticket.OpenedAt:dd/MM/yyyy HH:mm}",
            Font = UiFont(10F),
            ForeColor = Color.FromArgb(75, 85, 99),
            AutoSize = true,
            Location = new Point(24, 220)
        };

        var descriptionLabel = new Label
        {
            Text = "Descrição",
            Font = UiFont(10F),
            ForeColor = Color.FromArgb(28, 28, 30),
            AutoSize = true,
            Location = new Point(24, 250)
        };

        var descriptionBox = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            ReadOnly = true,
            Width = 440,
            Height = 75,
            Location = new Point(24, 272),
            Text = string.IsNullOrWhiteSpace(ticket.Description) ? ticket.Title : ticket.Description,
            Font = UiFont(10F),
            ForeColor = Color.FromArgb(17, 24, 39),
            BackColor = Color.White,
            BorderStyle = BorderStyle.None
        };
        ApplyRoundedSurface(descriptionBox, 12, Color.FromArgb(220, 209, 209, 214));

        var button = new Button
        {
            Text = "Fechar",
            Width = 120,
            Height = 34,
            Location = new Point(344, 352),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(59, 130, 246),
            ForeColor = Color.White,
            Font = UiFont(10F)
        };
        button.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(button, 11, Color.FromArgb(0, 122, 255));
        button.Click += (_, _) => Close();

        Controls.Add(title);
        Controls.Add(status);
        Controls.Add(priority);
        Controls.Add(operatorName);
        Controls.Add(responsibleName);
        Controls.Add(requesterName);
        Controls.Add(createdAt);
        Controls.Add(descriptionLabel);
        Controls.Add(descriptionBox);
        Controls.Add(button);
    }

    private static string GetStatusText(TicketStatus status)
    {
        return status switch
        {
            TicketStatus.Open => "Aberto",
            TicketStatus.Pending => "Pendente",
            TicketStatus.Resolved => "Resolvido",
            TicketStatus.Closed => "Fechado",
            _ => "Desconhecido"
        };
    }

    private static string GetPriorityText(int priority)
    {
        return TicketPriorityHelper.GetPriorityLevel(priority) switch
        {
            TicketPriorityLevel.Critical => "Crítica",
            TicketPriorityLevel.High => "Alta",
            TicketPriorityLevel.Normal => "Média",
            _ => "Baixa"
        };
    }
}
