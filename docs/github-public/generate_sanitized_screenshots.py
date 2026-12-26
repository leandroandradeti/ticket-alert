from PIL import Image, ImageDraw, ImageFont
from pathlib import Path

ROOT = Path(__file__).resolve().parent


def load_font(size: int, bold: bool = False):
    try:
        return ImageFont.truetype(r"C:\Windows\Fonts\segoeui.ttf", size)
    except Exception:
        return ImageFont.load_default()


def add_text(draw, xy, text, fill, font, anchor=None):
    if anchor:
        draw.text(xy, text, font=font, fill=fill, anchor=anchor)
    else:
        draw.text(xy, text, font=font, fill=fill)


def create_ticket_list_image(output_path: Path):
    img = Image.new("RGB", (1280, 760), (245, 246, 248))
    draw = ImageDraw.Draw(img)

    # Background pane
    draw.rounded_rectangle((30, 30, 1250, 720), radius=18, fill=(255, 255, 255), outline=(220, 220, 220), width=2)

    # Header
    add_text(draw, (70, 55), "IT Support Monitor", (28, 29, 31), load_font(28, True))
    add_text(draw, (980, 60), "4 chamados", (90, 90, 90), load_font(18))

    # Cards
    y = 120
    for idx, (ticket_id, title, status, priority) in enumerate([
        (1001, "Acesso bloqueado no portal de treinamento", "Aberto", "Alta"),
        (1002, "Impressora de rede não conclui a fila", "Em atendimento", "Normal"),
        (1003, "Computador com inicialização lenta", "Pendente", "Normal"),
        (1004, "Solicitação de instalação de software", "Aberto", "Baixa"),
    ]):
        card_x0, card_y0 = 52, y + idx * 105
        card_x1, card_y1 = 1218, card_y0 + 88

        draw.rounded_rectangle((card_x0, card_y0, card_x1, card_y1), radius=16, fill=(250, 250, 250), outline=(208, 211, 216), width=2)
        add_text(draw, (card_x0 + 18, card_y0 + 20), f"#{ticket_id}", (93, 94, 98), load_font(16))
        add_text(draw, (card_x0 + 120, card_y0 + 18), title, (30, 35, 40), load_font(22, True))

        # Status badge
        badge_x = card_x0 + 18
        badge_y = card_y0 + 58
        draw.rounded_rectangle((badge_x, badge_y, badge_x + 130, badge_y + 26), radius=8, fill=(52, 152, 219))
        add_text(draw, (badge_x + 65, badge_y + 5), status, (255, 255, 255), load_font(15, True), anchor="ma")

        # Priority badge
        priority_x = badge_x + 150
        draw.rounded_rectangle((priority_x, badge_y, priority_x + 110, badge_y + 26), radius=8, fill=(245, 158, 11))
        add_text(draw, (priority_x + 55, badge_y + 5), priority, (255, 255, 255), load_font(15, True), anchor="ma")

        add_text(draw, (card_x0 + 300, card_y0 + 58), "Responsável: Equipe Demo | aberto recentemente", (107, 114, 124), load_font(15))

        # chevron
        add_text(draw, (card_x1 - 28, card_y0 + 10), ">", (160, 166, 175), load_font(26), anchor="mm")

    img.save(output_path)


def create_detail_image(output_path: Path):
    img = Image.new("RGB", (1200, 760), (245, 246, 248))
    draw = ImageDraw.Draw(img)

    # Panel
    draw.rounded_rectangle((40, 30, 1160, 720), radius=20, fill=(255, 255, 255), outline=(220, 220, 220), width=2)

    # title
    add_text(draw, (70, 60), "Detalhes do chamado", (30, 35, 40), load_font(28, True))
    add_text(draw, (70, 105), "Acesso bloqueado no portal de treinamento", (30, 35, 40), load_font(26, True))

    # badges
    draw.rounded_rectangle((70, 160, 220, 196), radius=10, fill=(59, 130, 246))
    add_text(draw, (145, 178), "Aberto", (255, 255, 255), load_font(16, True), anchor="mm")

    draw.rounded_rectangle((245, 160, 365, 196), radius=10, fill=(249, 115, 22))
    add_text(draw, (305, 178), "Alta", (255, 255, 255), load_font(16, True), anchor="mm")

    # generic metrics tiles
    metrics = [("Abertos", "12", (59, 130, 246)), ("Pendentes", "4", (245, 158, 11)), ("Críticos", "2", (239, 68, 68))]
    for i, (label, value, color) in enumerate(metrics):
        x = 70 + i * 168
        draw.rounded_rectangle((x, 220, x + 146, 320), radius=16, fill=(242, 244, 248), outline=(225, 228, 232), width=2)
        add_text(draw, (x + 20, 240), label, (95, 102, 112), load_font(15))
        add_text(draw, (x + 22, 270), value, color, load_font(32, True))

    # card info
    add_text(draw, (70, 360), "Operador: Marcos Exemplo", (70, 75, 80), load_font(18))
    add_text(draw, (70, 395), "Responsável: Equipe de Suporte Demo", (70, 75, 80), load_font(18))
    add_text(draw, (70, 430), "Solicitante: Usuário Demo", (70, 75, 80), load_font(18))

    # description block
    block = (70, 475, 1090, 670)
    draw.rounded_rectangle(block, radius=18, fill=(247, 248, 250), outline=(229, 233, 236), width=2)
    add_text(draw, (90, 500), "Descrição do chamado", (31, 41, 55), load_font(20, True))
    add_text(draw, (90, 540), "O usuário de demonstração não consegue entrar no portal de treinamento.", (65, 66, 68), load_font(18))
    add_text(draw, (90, 575), "Conteúdo fictício, sem informações de pessoas ou infraestrutura reais.", (79, 91, 102), load_font(17))

    img.save(output_path)


if __name__ == "__main__":
    (ROOT / "ticket-list-public.png").parent.mkdir(parents=True, exist_ok=True)
    create_ticket_list_image(ROOT / "ticket-list-public.png")
    create_detail_image(ROOT / "ticket-details-public.png")
    print("Screenshots sanitizados gerados em:", ROOT)
