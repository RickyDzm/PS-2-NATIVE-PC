#include "quickmenu.hpp"

#include <algorithm>
#include <cstring>

#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <objidl.h>
#include <gdiplus.h>
#endif

namespace quickmenu {
namespace {

constexpr int kEntries = 12;
constexpr Command kCommands[kEntries] = {
    Command::resume,   Command::save,     Command::load,       Command::look,
    Command::scale,    Command::sharp_2d, Command::overscan,   Command::fullscreen,
    Command::keys,     Command::change_keys, Command::cheats,  Command::quit
};
constexpr const char *kKeys[kEntries] = {"F1", "F5", "F8", "F2", "", "", "", "F11", "", "", "", ""};
constexpr int kVisibleRows = 11;

struct RowContent {
    std::string label;
    std::string value;
    std::string hotkey;
    bool is_danger = false;
    bool is_subtle = false;
};

RowContent build_row(int i, const Values &v, bool quit_armed) {
    RowContent r;
    r.hotkey = kKeys[i];
    switch (kCommands[i]) {
    case Command::resume: r.label = "Resume Game"; break;
    case Command::save: r.label = "Quick Save"; break;
    case Command::load: r.label = "Quick Load"; break;
    case Command::look:
        r.label = "Picture Look";
        r.value = "<  " + v.look + "  >";
        break;
    case Command::scale: {
        const char *label = v.scale_next == 1 ? "1x (480p)" : v.scale_next == 2 ? "2x (720p)" : v.scale_next == 3 ? "3x (1080p)" : "4x (4K)";
        r.label = "Resolution";
        r.value = std::string("<  ") + label + "  >";
        break;
    }
    case Command::sharp_2d: {
        static const char *const kNames[] = {"Soft", "Sharp", "Sharpest"};
        const auto name = [](int n) { return kNames[n >= 0 && n <= 2 ? n : 1]; };
        r.label = "2D Text & Menus";
        if (v.sharp_locked) {
            r.value = std::string(name(v.sharp_now)) + " (PS2_SHARP_2D)";
            r.is_subtle = true;
        } else {
            r.value = std::string("<  ") + name(v.sharp_next) + "  >" + (v.sharp_next != v.sharp_now ? " *" : "");
        }
        break;
    }
    case Command::overscan: {
        static const char *const kCrop[] = {"Off", "3%", "5%", "7%", "10%"};
        r.label = "Overscan Crop";
        r.value = std::string("<  ") + kCrop[v.overscan >= 0 && v.overscan <= 4 ? v.overscan : 0] + "  >";
        break;
    }
    case Command::fullscreen:
        r.label = "Display Mode";
        r.value = v.fullscreen ? "<  Fullscreen  >" : "<  Windowed  >";
        break;
    case Command::keys:
        r.label = "Show Controls";
        r.value = "View";
        break;
    case Command::change_keys:
        r.label = "Change Keymap";
        r.value = "Configure >";
        break;
    case Command::cheats: {
        int active = 0;
        for (const auto &c : v.cheat_rows) if (c.enabled) ++active;
        r.label = "Cheats";
        if (!v.cheat_rows.empty())
            r.value = std::to_string(active) + "/" + std::to_string(v.cheat_rows.size()) + " ON  >";
        else
            r.value = "Toggle  >";
        break;
    }
    case Command::quit:
        r.label = quit_armed ? "Confirm Quit? Press Enter / Cross again" : "Quit Game";
        r.is_danger = quit_armed;
        break;
    default: break;
    }
    return r;
}

#ifdef _WIN32

void ensure_gdiplus() {
    static const ULONG_PTR token = [] {
        ULONG_PTR t = 0;
        Gdiplus::GdiplusStartupInput input;
        Gdiplus::GdiplusStartup(&t, &input, nullptr);
        return t;
    }();
    (void)token;
}

std::wstring to_wide(const std::string &s) {
    if (s.empty()) return {};
    const int n = MultiByteToWideChar(CP_UTF8, 0, s.data(), static_cast<int>(s.size()), nullptr, 0);
    if (n <= 0) return {};
    std::wstring out(static_cast<std::size_t>(n), L'\0');
    MultiByteToWideChar(CP_UTF8, 0, s.data(), static_cast<int>(s.size()), out.data(), n);
    return out;
}

void add_round_rect(Gdiplus::GraphicsPath &path, float x, float y, float w, float h, float r) {
    const float d = r * 2.0f;
    path.AddArc(x, y, d, d, 180.0f, 90.0f);
    path.AddArc(x + w - d, y, d, d, 270.0f, 90.0f);
    path.AddArc(x + w - d, y + h - d, d, d, 0.0f, 90.0f);
    path.AddArc(x, y + h - d, d, d, 90.0f, 90.0f);
    path.CloseFigure();
}

void fill_round_rect(Gdiplus::Graphics &g, float x, float y, float w, float h, float r, Gdiplus::Color fill, Gdiplus::Color border, float border_w = 1.0f) {
    Gdiplus::GraphicsPath path;
    add_round_rect(path, x, y, w, h, r);
    Gdiplus::SolidBrush br(fill);
    g.FillPath(&br, &path);
    if (border.GetA() > 0 && border_w > 0.0f) {
        Gdiplus::Pen pen(border, border_w);
        g.DrawPath(&pen, &path);
    }
}

void copy_argb_to_rgba(Gdiplus::Bitmap &bmp, int w, int h, Picture &out) {
    Gdiplus::BitmapData data{};
    Gdiplus::Rect rc(0, 0, w, h);
    out.rgba.assign(static_cast<std::size_t>(w) * static_cast<std::size_t>(h), 0);
    if (bmp.LockBits(&rc, Gdiplus::ImageLockModeRead, PixelFormat32bppARGB, &data) != Gdiplus::Ok) return;
    const auto *src_bytes = static_cast<const std::uint8_t *>(data.Scan0);
    for (int y = 0; y < h; ++y) {
        const auto *row = reinterpret_cast<const std::uint32_t *>(src_bytes + y * data.Stride);
        std::uint32_t *dst = out.rgba.data() + static_cast<std::size_t>(y) * static_cast<std::size_t>(w);
        for (int x = 0; x < w; ++x) {
            const std::uint32_t p = row[x];  // BGRA in little-endian memory
            dst[x] = (p & 0xFF00FF00u) | ((p & 0x00FF0000u) >> 16) | ((p & 0x000000FFu) << 16);
        }
    }
    bmp.UnlockBits(&data);
}

void draw_str(Gdiplus::Graphics &g, const std::string &text, const Gdiplus::Font &font, Gdiplus::Color color,
              float x, float y, float w, float h, Gdiplus::StringAlignment align) {
    if (text.empty()) return;
    const std::wstring ws = to_wide(text);
    Gdiplus::StringFormat fmt;
    fmt.SetAlignment(align);
    fmt.SetLineAlignment(Gdiplus::StringAlignmentCenter);
    fmt.SetTrimming(Gdiplus::StringTrimmingEllipsisCharacter);
    fmt.SetFormatFlags(Gdiplus::StringFormatFlagsNoWrap);
    Gdiplus::SolidBrush br(color);
    Gdiplus::RectF rc(x, y, w, h);
    g.DrawString(ws.c_str(), static_cast<int>(ws.size()), &font, rc, &fmt, &br);
}

float measure_str_w(Gdiplus::Graphics &g, const std::string &text, const Gdiplus::Font &font) {
    if (text.empty()) return 0.0f;
    const std::wstring ws = to_wide(text);
    Gdiplus::RectF bound;
    g.MeasureString(ws.c_str(), static_cast<int>(ws.size()), &font, Gdiplus::PointF(0.0f, 0.0f), &bound);
    return bound.Width;
}

struct Theme {
    Gdiplus::Color bg_top{245, 16, 21, 34};
    Gdiplus::Color bg_bot{245, 11, 14, 24};
    Gdiplus::Color border{225, 68, 84, 122};
    Gdiplus::Color divider{165, 52, 66, 98};
    Gdiplus::Color title{255, 248, 250, 254};
    Gdiplus::Color subtitle{255, 148, 164, 194};
    Gdiplus::Color section{255, 245, 198, 92};
    Gdiplus::Color text{255, 228, 234, 244};
    Gdiplus::Color muted{255, 148, 163, 188};
    Gdiplus::Color accent{255, 59, 130, 246};
    Gdiplus::Color accent_b{255, 245, 176, 36};
    Gdiplus::Color accent_bright{255, 125, 185, 252};
    Gdiplus::Color bar_fill_a{240, 37, 99, 235};
    Gdiplus::Color bar_fill_b{235, 29, 78, 216};
    Gdiplus::Color bar_border{255, 125, 185, 252};
    Gdiplus::Color danger_fill{245, 220, 38, 38};
    Gdiplus::Color danger_border{255, 252, 165, 165};
    Gdiplus::Color warn_fill{230, 180, 83, 9};
    Gdiplus::Color key_bg{220, 30, 38, 56};
    Gdiplus::Color key_bg_lit{195, 18, 52, 138};
    Gdiplus::Color key_border{220, 88, 108, 148};
    Gdiplus::Color val_pill{215, 28, 36, 54};
    Gdiplus::Color badge_bg{220, 28, 42, 72};
    Gdiplus::Color track_bg{160, 42, 54, 80};
    Gdiplus::Color on_green{245, 22, 163, 74};
    Gdiplus::Color off_slate{210, 56, 68, 94};
};

void paint_panel_shell(Gdiplus::Graphics &g, int w, int h, const Theme &t) {
    g.SetSmoothingMode(Gdiplus::SmoothingModeAntiAlias);
    g.SetTextRenderingHint(Gdiplus::TextRenderingHintAntiAliasGridFit);
    g.Clear(Gdiplus::Color(0, 0, 0, 0));

    Gdiplus::GraphicsPath panel;
    add_round_rect(panel, 1.0f, 1.0f, static_cast<float>(w - 2), static_cast<float>(h - 2), 14.0f);
    Gdiplus::LinearGradientBrush grad(Gdiplus::PointF(0.0f, 0.0f), Gdiplus::PointF(0.0f, static_cast<float>(h)), t.bg_top, t.bg_bot);
    g.FillPath(&grad, &panel);

    // Top dual-gradient accent strip clipped to rounded panel shell
    const auto st = g.Save();
    g.SetClip(&panel);
    Gdiplus::LinearGradientBrush strip(Gdiplus::PointF(0.0f, 0.0f), Gdiplus::PointF(static_cast<float>(w), 0.0f), t.accent_b, t.accent);
    g.FillRectangle(&strip, 0.0f, 0.0f, static_cast<float>(w), 4.0f);
    g.Restore(st);

    Gdiplus::Pen border(t.border, 1.4f);
    g.DrawPath(&border, &panel);
}

void draw_scrollbar(Gdiplus::Graphics &g, float x, float y, float h, int total, int shown, int top, const Theme &t) {
    if (total <= shown || h <= 0.0f) return;
    fill_round_rect(g, x, y, 5.0f, h, 2.5f, t.track_bg, Gdiplus::Color(0, 0, 0, 0));
    const float thumb_h = std::max(22.0f, h * static_cast<float>(shown) / static_cast<float>(total));
    const float range = std::max(1, total - shown);
    const float thumb_y = y + (h - thumb_h) * (static_cast<float>(top) / range);
    fill_round_rect(g, x, thumb_y, 5.0f, thumb_h, 2.5f, t.accent_bright, Gdiplus::Color(0, 0, 0, 0));
}

void draw_toggle_pill(Gdiplus::Graphics &g, float x, float y, float w, float h, bool on, const Theme &t) {
    fill_round_rect(g, x, y, w, h, h * 0.5f, on ? t.on_green : t.off_slate,
                    on ? Gdiplus::Color(255, 74, 222, 128) : Gdiplus::Color(180, 96, 114, 148), 1.0f);
    const float d = h - 6.0f;
    const float cx = on ? (x + w - d - 3.0f) : (x + 3.0f);
    Gdiplus::SolidBrush dot(Gdiplus::Color(255, 255, 255, 255));
    g.FillEllipse(&dot, cx, y + 3.0f, d, d);
}

#else

// Portable bitmap fallback for Linux / macOS
constexpr const char *kFont[95] = {
    "..... ..... ..... ..... ..... ..... ..... .....", "..#.. ..#.. ..#.. ..#.. ..#.. ..... ..#.. .....",
    ".#.#. .#.#. ..... ..... ..... ..... ..... .....", ".#.#. .#.#. ##### .#.#. ##### .#.#. .#.#. .....",
    "..#.. .#### #.#.. .###. ..#.# ####. ..#.. .....", "##... ##..# ...#. ..#.. .#... #..## ...## .....",
    ".##.. #..#. #.#.. .#... #.#.# #..#. .##.# .....", "..#.. ..#.. ..... ..... ..... ..... ..... .....",
    "...#. ..#.. .#... .#... .#... ..#.. ...#. .....", ".#... ..#.. ...#. ...#. ...#. ..#.. .#... .....",
    "..... ..#.. #.#.# .###. #.#.# ..#.. ..... .....", "..... ..#.. ..#.. ##### ..#.. ..#.. ..... .....",
    "..... ..... ..... ..... ..... .##.. ..#.. .#...", "..... ..... ..... ##### ..... ..... ..... .....",
    "..... ..... ..... ..... ..... .##.. .##.. .....", "..... ....# ...#. ..#.. .#... #.... ..... .....",
    ".###. #...# #..## #.#.# ##..# #...# .###. .....", "..#.. .##.. ..#.. ..#.. ..#.. ..#.. .###. .....",
    ".###. #...# ....# ...#. ..#.. .#... ##### .....", "##### ...#. ..#.. ...#. ....# #...# .###. .....",
    "...#. ..##. .#.#. #..#. ##### ...#. ...#. .....", "##### #.... ####. ....# ....# #...# .###. .....",
    "..##. .#... #.... ####. #...# #...# .###. .....", "##### ....# ...#. ..#.. .#... .#... .#... .....",
    ".###. #...# #...# .###. #...# #...# .###. .....", ".###. #...# #...# .#### ....# ...#. .##.. .....",
    "..... .##.. .##.. ..... .##.. .##.. ..... .....", "..... .##.. .##.. ..... .##.. ..#.. .#... .....",
    "...#. ..#.. .#... #.... .#... ..#.. ...#. .....", "..... ..... ##### ..... ##### ..... ..... .....",
    ".#... ..#.. ...#. ....# ...#. ..#.. .#... .....", ".###. #...# ....# ...#. ..#.. ..... ..#.. .....",
    ".###. #...# ....# .##.# #.#.# #.#.# .###. .....", ".###. #...# #...# ##### #...# #...# #...# .....",
    "####. #...# #...# ####. #...# #...# ####. .....", ".###. #...# #.... #.... #.... #...# .###. .....",
    "####. #...# #...# #...# #...# #...# ####. .....", "##### #.... #.... ####. #.... #.... ##### .....",
    "##### #.... #.... ####. #.... #.... #.... .....", ".###. #...# #.... #.### #...# #...# .#### .....",
    "#...# #...# #...# ##### #...# #...# #...# .....", ".###. ..#.. ..#.. ..#.. ..#.. ..#.. .###. .....",
    "..### ...#. ...#. ...#. ...#. #..#. .##.. .....", "#...# #..#. #.#.. ##... #.#.. #..#. #...# .....",
    "#.... #.... #.... #.... #.... #.... ##### .....", "#...# ##.## #.#.# #.#.# #...# #...# #...# .....",
    "#...# #...# ##..# #.#.# #..## #...# #...# .....", ".###. #...# #...# #...# #...# #...# .###. .....",
    "####. #...# #...# ####. #.... #.... #.... .....", ".###. #...# #...# #...# #.#.# #..#. .##.# .....",
    "####. #...# #...# ####. #.#.. #..#. #...# .....", ".#### #.... #.... .###. ....# ....# ####. .....",
    "##### ..#.. ..#.. ..#.. ..#.. ..#.. ..#.. .....", "#...# #...# #...# #...# #...# #...# .###. .....",
    "#...# #...# #...# #...# #...# .#.#. ..#.. .....", "#...# #...# #...# #.#.# #.#.# #.#.# .#.#. .....",
    "#...# #...# .#.#. ..#.. .#.#. #...# #...# .....", "#...# #...# .#.#. ..#.. ..#.. ..#.. ..#.. .....",
    "##### ....# ...#. ..#.. .#... #.... ##### .....", ".###. .#... .#... .#... .#... .#... .###. .....",
    "..... #.... .#... ..#.. ...#. ....# ..... .....", ".###. ...#. ...#. ...#. ...#. ...#. .###. .....",
    "..#.. .#.#. #...# ..... ..... ..... ..... .....", "..... ..... ..... ..... ..... ..... ##### .....",
    ".#... ..#.. ..... ..... ..... ..... ..... .....", "..... ..... .###. ....# .#### #...# .#### .....",
    "#.... #.... #.##. ##..# #...# #...# ####. .....", "..... ..... .###. #.... #.... #...# .###. .....",
    "....# ....# .##.# #..## #...# #...# .#### .....", "..... ..... .###. #...# ##### #.... .###. .....",
    "..##. .#..# .#... ###.. .#... .#... .#... .....", "..... ..... .#### #...# #...# .#### ....# .###.",
    "#.... #.... #.##. ##..# #...# #...# #...# .....", "..#.. ..... .##.. ..#.. ..#.. ..#.. .###. .....",
    "...#. ..... ..##. ...#. ...#. ...#. #..#. .##..", "#.... #.... #..#. #.#.. ##... #.#.. #..#. .....",
    ".##.. ..#.. ..#.. ..#.. ..#.. ..#.. .###. .....", "..... ..... ##.#. #.#.# #.#.# #.#.# #.#.# .....",
    "..... ..... #.##. ##..# #...# #...# #...# .....", "..... ..... .###. #...# #...# #...# .###. .....",
    "..... ..... ####. #...# #...# ####. #.... #....", "..... ..... .#### #...# #...# .#### ....# ....#",
    "..... ..... #.##. ##..# #.... #.... #.... .....", "..... ..... .###. #.... .###. ....# ####. .....",
    ".#... .#... ###.. .#... .#... .#..# ..##. .....", "..... ..... #...# #...# #...# #..## .##.# .....",
    "..... ..... #...# #...# #...# .#.#. ..#.. .....", "..... ..... #...# #...# #.#.# #.#.# .#.#. .....",
    "..... ..... #...# .#.#. ..#.. .#.#. #...# .....", "..... ..... #...# #...# #...# .#### ....# .###.",
    "..... ..... ##### ...#. ..#.. .#... ##### .....", "...#. ..#.. ..#.. .#... ..#.. ..#.. ...#. .....",
    "..#.. ..#.. ..#.. ..#.. ..#.. ..#.. ..#.. .....", ".#... ..#.. ..#.. ...#. ..#.. ..#.. .#... .....",
    "..... ..... .#... #.#.# ...#. ..... ..... .....",
};

constexpr std::uint32_t rgba(int r, int g, int b, int a) {
    return static_cast<std::uint32_t>(r) | static_cast<std::uint32_t>(g) << 8 | static_cast<std::uint32_t>(b) << 16 | static_cast<std::uint32_t>(a) << 24;
}
constexpr std::uint32_t kPanel = rgba(15, 19, 28, 236), kFrame = rgba(64, 78, 108, 255), kTitle = rgba(244, 247, 253, 255),
                        kText = rgba(226, 232, 242, 255), kBar = rgba(37, 99, 235, 245), kBarText = rgba(255, 255, 255, 255),
                        kDim = rgba(148, 162, 184, 255), kBarDim = rgba(210, 228, 255, 255);

struct Canvas {
    Picture &p;
    void fill(int x, int y, int w, int h, std::uint32_t color) {
        const int x0 = std::max(0, x), y0 = std::max(0, y), x1 = std::min(p.width, x + w), y1 = std::min(p.height, y + h);
        for (int j = y0; j < y1; ++j) std::fill(p.rgba.begin() + j * p.width + x0, p.rgba.begin() + j * p.width + x1, color);
    }
    void text(int x, int y, int s, const std::string &line, std::uint32_t color) {
        for (unsigned char c : line) {
            const char *glyph = kFont[(c >= 32 && c <= 126 ? c : '?') - 32];
            for (int row = 0; row < 8; ++row)
                for (int col = 0; col < 5; ++col)
                    if (glyph[row * 6 + col] == '#') fill(x + col * s, y + row * s, s, s, color);
            x += 6 * s;
        }
    }
};

#endif

}  // namespace

int Menu::count() const {
    if (page_ == Page::keys) return key_rows_ + 2;
    if (page_ == Page::cheats) return cheat_rows_ + 1;
    return kEntries;
}

void Menu::fit() {
    const int total = page_ == Page::cheats ? cheat_rows_ : key_rows_;
    const int shown = std::min(total, kVisibleRows);
    if (selected_ < total) {
        if (selected_ < top_) top_ = selected_;
        if (selected_ >= top_ + shown) top_ = selected_ - shown + 1;
    }
    top_ = std::clamp(top_, 0, std::max(0, total - shown));
}

bool Menu::back() {
    if (page_ == Page::main) return false;
    page_ = Page::main;
    selected_ = main_selected_;
    capturing_ = false;
    defaults_armed_ = false;
    return true;
}

void Menu::open() {
    open_ = true;
    quit_armed_ = false;
    page_ = Page::main;
    capturing_ = false;
    defaults_armed_ = false;
    top_ = 0;
    selected_ = 0;
}

void Menu::move(int delta) {
    quit_armed_ = false;
    defaults_armed_ = false;
    const int n = count();
    selected_ = (selected_ + delta % n + n) % n;
    if (page_ == Page::keys || page_ == Page::cheats) fit();
}

Command Menu::choose() {
    if (page_ == Page::keys) {
        if (selected_ < key_rows_) {
            capturing_ = true;
            return Command::key_edit;
        }
        if (selected_ == key_rows_) {
            if (!defaults_armed_) {
                defaults_armed_ = true;
                return Command::none;
            }
            defaults_armed_ = false;
            return Command::key_defaults;
        }
        back();
        return Command::none;
    }
    if (page_ == Page::cheats) {
        if (selected_ < cheat_rows_) return Command::cheat_toggle;
        back();
        return Command::none;
    }
    const Command c = kCommands[selected_];
    if (c == Command::change_keys || c == Command::cheats) {
        main_selected_ = selected_;
        page_ = (c == Command::cheats) ? Page::cheats : Page::keys;
        selected_ = 0;
        top_ = 0;
        capturing_ = false;
        defaults_armed_ = false;
        return c;
    }
    if (c != Command::quit) return c;
    if (quit_armed_) return c;
    quit_armed_ = true;
    return Command::none;
}

Command Menu::side() const {
    if (page_ == Page::keys) return Command::none;
    if (page_ == Page::cheats) return selected_ < cheat_rows_ ? Command::cheat_toggle : Command::none;
    const Command c = kCommands[selected_];
    return c == Command::look || c == Command::scale || c == Command::sharp_2d || c == Command::overscan || c == Command::fullscreen ? c : Command::none;
}

bool Menu::select_at(int x, int y) {
    if (page_ == Page::keys || page_ == Page::cheats) {
        if (capturing_ || entry_h_ <= 0 || x < entry_x_ || x >= entry_x_ + entry_w_) return false;
        const int total = page_ == Page::cheats ? cheat_rows_ : key_rows_;
        const int foot_count = page_ == Page::cheats ? 1 : 2;
        int now = -1;
        if (y >= rows_y_ && y < rows_y_ + keys_shown_ * entry_h_) now = top_ + (y - rows_y_) / entry_h_;
        else if (y >= footer_y_ && y < footer_y_ + foot_count * entry_h_) now = total + (y - footer_y_) / entry_h_;
        if (now < 0) return false;
        if (now != selected_) defaults_armed_ = false;
        selected_ = now;
        return true;
    }
    if (entry_h_ <= 0 || x < entry_x_ || x >= entry_x_ + entry_w_) return false;
    int now = -1;
    for (int i = 0; i < kEntries; ++i) {
        if (y >= main_row_y_[i] && y < main_row_y_[i] + entry_h_) {
            now = i;
            break;
        }
    }
    if (now < 0) return false;
    if (now != selected_) quit_armed_ = false;
    selected_ = now;
    return true;
}

void Menu::draw_keys(int window_width, int window_height, const Values &values, Picture &out) {
    key_rows_ = static_cast<int>(values.key_rows.size());
    fit();
    const int n = key_rows_, shown = std::min(n, kVisibleRows);
    keys_shown_ = shown;

#ifdef _WIN32
    ensure_gdiplus();
    const float sc = std::clamp(std::min(static_cast<float>(window_height) / 680.0f, static_cast<float>(window_width) / 960.0f), 0.72f, 1.85f);
    const int pad = static_cast<int>(20.0f * sc);
    const int hdr_h = static_cast<int>(46.0f * sc);
    const int row_h = static_cast<int>(30.0f * sc);
    const int foot_h = static_cast<int>(64.0f * sc);
    out.width = std::clamp(static_cast<int>(640.0f * sc), 380, std::max(380, window_width - 32));
    out.height = pad + hdr_h + shown * row_h + static_cast<int>(8.0f * sc) + 2 * row_h + foot_h + pad;
    out.x = std::max(0, (window_width - out.width) / 2);
    out.y = std::max(0, (window_height - out.height) / 2);

    Gdiplus::Bitmap bmp(out.width, out.height, PixelFormat32bppARGB);
    Gdiplus::Graphics g(&bmp);
    const Theme t;
    paint_panel_shell(g, out.width, out.height, t);

    Gdiplus::FontFamily segoe(L"Segoe UI");
    Gdiplus::Font title_f(&segoe, 15.5f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    Gdiplus::Font row_f(&segoe, 13.0f * sc, Gdiplus::FontStyleRegular, Gdiplus::UnitPixel);
    Gdiplus::Font bold_f(&segoe, 13.0f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    Gdiplus::Font small_f(&segoe, 11.2f * sc, Gdiplus::FontStyleRegular, Gdiplus::UnitPixel);

    const float px = static_cast<float>(pad);
    const float pw = static_cast<float>(out.width - 2 * pad);
    float y = static_cast<float>(pad);

    draw_str(g, "Change Keymap", title_f, t.title, px, y, pw * 0.65f, 28.0f * sc, Gdiplus::StringAlignmentNear);
    if (n > shown) {
        const std::string range = std::to_string(top_ + 1) + "-" + std::to_string(top_ + shown) + " / " + std::to_string(n);
        fill_round_rect(g, px + pw - 74.0f * sc, y + 3.0f * sc, 74.0f * sc, 22.0f * sc, 6.0f, t.badge_bg, Gdiplus::Color(0, 0, 0, 0));
        draw_str(g, range, small_f, t.accent_bright, px + pw - 74.0f * sc, y + 3.0f * sc, 74.0f * sc, 22.0f * sc, Gdiplus::StringAlignmentCenter);
    }
    y += 34.0f * sc;
    {
        Gdiplus::Pen div(t.divider, 1.0f);
        g.DrawLine(&div, px, y, px + pw, y);
    }
    y += 10.0f * sc;

    entry_x_ = out.x + pad;
    entry_w_ = out.width - 2 * pad;
    entry_h_ = row_h;
    rows_y_ = out.y + static_cast<int>(y);

    const auto draw_key_row = [&](int index, const std::string &left, const std::string &right, bool capture_row, bool armed_danger) {
        const bool lit = index == selected_;
        const float ry = y;
        const float rh = static_cast<float>(row_h);
        if (lit) {
            const Gdiplus::Color fill = capture_row ? t.warn_fill : armed_danger ? t.danger_fill : t.bar_fill_a;
            const Gdiplus::Color brd = capture_row ? Gdiplus::Color(255, 251, 191, 36) : armed_danger ? t.danger_border : t.bar_border;
            fill_round_rect(g, px, ry + 1.0f, pw - (n > shown ? 10.0f * sc : 0.0f), rh - 2.0f, 6.0f, fill, brd, 1.0f);
        } else if ((index % 2) == 1 && index < n) {
            fill_round_rect(g, px, ry + 1.0f, pw - (n > shown ? 10.0f * sc : 0.0f), rh - 2.0f, 6.0f, Gdiplus::Color(40, 255, 255, 255), Gdiplus::Color(0, 0, 0, 0));
        }
        const Gdiplus::Color fg = lit ? Gdiplus::Color(255, 255, 255, 255) : t.text;
        draw_str(g, left, lit ? bold_f : row_f, fg, px + 10.0f * sc, ry, pw * 0.48f, rh, Gdiplus::StringAlignmentNear);
        if (!right.empty()) {
            const float right_pad = (n > shown ? 16.0f : 8.0f) * sc;
            const float kw = std::min(pw * 0.42f, std::max(64.0f * sc, measure_str_w(g, right, small_f) + 16.0f * sc));
            const float kx = px + pw - kw - right_pad;
            fill_round_rect(g, kx, ry + 4.0f * sc, kw, rh - 8.0f * sc, 5.0f, lit ? t.key_bg_lit : t.val_pill, Gdiplus::Color(0, 0, 0, 0));
            draw_str(g, right, small_f, lit ? Gdiplus::Color(255, 255, 255, 255) : t.accent_bright, kx + 4.0f, ry, kw - 8.0f, rh, Gdiplus::StringAlignmentCenter);
        }
        y += rh;
    };

    const float list_start_y = y;
    for (int r = 0; r < shown; ++r) {
        const int idx = top_ + r;
        const Values::KeyRow &row = values.key_rows[idx];
        if (idx == selected_ && capturing_)
            draw_key_row(idx, "Press any key or mouse button... (Esc: cancel)", "", true, false);
        else
            draw_key_row(idx, row.label, row.keys, false, false);
    }
    draw_scrollbar(g, px + pw - 6.0f * sc, list_start_y + 2.0f, shown * static_cast<float>(row_h) - 4.0f, n, shown, top_, t);

    y += 8.0f * sc;
    footer_y_ = out.y + static_cast<int>(y);
    draw_key_row(n, defaults_armed_ ? "Confirm Reset Defaults? Press Enter / Cross again" : "Restore Default Keys", "", false, defaults_armed_);
    draw_key_row(n + 1, "Back to Quick Menu", "", false, false);

    y += 8.0f * sc;
    {
        Gdiplus::Pen div(t.divider, 1.0f);
        g.DrawLine(&div, px, y, px + pw, y);
    }
    y += 8.0f * sc;
    if (!values.key_note.empty()) {
        draw_str(g, values.key_note, small_f, t.accent_bright, px, y, pw, 18.0f * sc, Gdiplus::StringAlignmentNear);
    }
    y += 20.0f * sc;
    draw_str(g, "Enter/Click: Rebind   |   Esc/Circle: Back   |   Reserved: F1, F2, F5, F8, F9, F11", small_f, t.muted, px, y, pw, 18.0f * sc, Gdiplus::StringAlignmentNear);

    copy_argb_to_rgba(bmp, out.width, out.height, out);
#else
    static const std::string kTitleText = "Change keys", kHint = "Enter/click: rebind   Esc/Circle: back";
    const int pad = 8, bar_h = 12, bar_pad = 5, label_chars = 18, keys_chars = 30, cols = 58;
    const int units_w = 2 * pad + 2 * bar_pad + cols * 6;
    const int units_h = pad + 8 + 12 + shown * bar_h + 3 + 2 * bar_h + 11 + 12 + 8 + pad;
    const int s = std::clamp(std::min(window_height * 4 / 5 / units_h, window_width * 23 / 25 / units_w), 1, 6);
    out.width = units_w * s;
    out.height = units_h * s;
    out.x = std::max(0, (window_width - out.width) / 2);
    out.y = std::max(0, (window_height - out.height) / 2);
    out.rgba.assign(static_cast<std::size_t>(out.width) * out.height, kPanel);
    Canvas c{out};
    const int frame = std::max(1, s / 2);
    c.fill(0, 0, out.width, frame, kFrame);
    c.fill(0, out.height - frame, out.width, frame, kFrame);
    c.fill(0, 0, frame, out.height, kFrame);
    c.fill(out.width - frame, 0, frame, out.height, kFrame);
    const auto fit_text = [](const std::string &t, std::size_t max) { return t.size() <= max ? t : t.substr(0, max - 3) + "..."; };
    const int text_x = (pad + bar_pad) * s, inner_w = out.width - 2 * pad * s;
    int y = pad * s;
    c.text(text_x, y, s, kTitleText, kTitle);
    y += 14 * s;
    c.fill(pad * s, y, inner_w, frame, kFrame);
    y += 6 * s;
    entry_x_ = out.x + pad * s;
    entry_w_ = inner_w;
    entry_h_ = bar_h * s;
    rows_y_ = out.y + y;
    const auto line = [&](int index, const std::string &left, const std::string &right) {
        const bool lit = index == selected_;
        if (lit) c.fill(pad * s, y, inner_w, bar_h * s, kBar);
        const std::uint32_t color = lit ? kBarText : kText;
        c.text(text_x, y + 2 * s, s, left, color);
        if (!right.empty()) c.text(text_x + (label_chars + 1) * 6 * s, y + 2 * s, s, fit_text(right, keys_chars), color);
        y += bar_h * s;
    };
    for (int r = 0; r < shown; ++r) {
        const int idx = top_ + r;
        const Values::KeyRow &row = values.key_rows[idx];
        line(idx, idx == selected_ && capturing_ ? "Press key or mouse..." : row.label, idx == selected_ && capturing_ ? "" : row.keys);
    }
    y += 3 * s;
    footer_y_ = out.y + y;
    line(n, defaults_armed_ ? "Confirm reset defaults?" : "Restore default keys", "");
    line(n + 1, "Back", "");
    y += 5 * s;
    c.fill(pad * s, y, inner_w, frame, kFrame);
    y += 6 * s;
    c.text(text_x, y, s, kHint, kDim);
#endif
}

void Menu::draw_cheats(int window_width, int window_height, const Values &values, Picture &out) {
    cheat_rows_ = static_cast<int>(values.cheat_rows.size());
    fit();
    const int n = cheat_rows_, shown = std::min(n, kVisibleRows);
    keys_shown_ = shown;

#ifdef _WIN32
    ensure_gdiplus();
    const float sc = std::clamp(std::min(static_cast<float>(window_height) / 660.0f, static_cast<float>(window_width) / 960.0f), 0.72f, 1.85f);
    const int pad = static_cast<int>(20.0f * sc);
    const int hdr_h = static_cast<int>(46.0f * sc);
    const int row_h = static_cast<int>(32.0f * sc);
    const int foot_h = static_cast<int>(42.0f * sc);
    const int list_rows = std::max(1, shown);
    out.width = std::clamp(static_cast<int>(560.0f * sc), 360, std::max(360, window_width - 32));
    out.height = pad + hdr_h + list_rows * row_h + static_cast<int>(10.0f * sc) + row_h + foot_h + pad;
    out.x = std::max(0, (window_width - out.width) / 2);
    out.y = std::max(0, (window_height - out.height) / 2);

    Gdiplus::Bitmap bmp(out.width, out.height, PixelFormat32bppARGB);
    Gdiplus::Graphics g(&bmp);
    const Theme t;
    paint_panel_shell(g, out.width, out.height, t);

    Gdiplus::FontFamily segoe(L"Segoe UI");
    Gdiplus::Font title_f(&segoe, 15.5f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    Gdiplus::Font row_f(&segoe, 13.0f * sc, Gdiplus::FontStyleRegular, Gdiplus::UnitPixel);
    Gdiplus::Font bold_f(&segoe, 13.0f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    Gdiplus::Font small_f(&segoe, 11.2f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    Gdiplus::Font hint_f(&segoe, 11.0f * sc, Gdiplus::FontStyleRegular, Gdiplus::UnitPixel);

    const float px = static_cast<float>(pad);
    const float pw = static_cast<float>(out.width - 2 * pad);
    float y = static_cast<float>(pad);

    int active_cheats = 0;
    for (const auto &ch : values.cheat_rows) if (ch.enabled) ++active_cheats;
    draw_str(g, "Cheats", title_f, t.title, px, y, pw * 0.50f, 28.0f * sc, Gdiplus::StringAlignmentNear);
    {
        const std::string badge = std::to_string(active_cheats) + " / " + std::to_string(n) + " ON";
        const float bw = 78.0f * sc;
        fill_round_rect(g, px + pw - bw, y + 3.0f * sc, bw, 22.0f * sc, 11.0f,
                        active_cheats > 0 ? Gdiplus::Color(220, 20, 83, 45) : t.badge_bg,
                        active_cheats > 0 ? Gdiplus::Color(255, 74, 222, 128) : Gdiplus::Color(0, 0, 0, 0), 1.0f);
        draw_str(g, badge, small_f, active_cheats > 0 ? Gdiplus::Color(255, 134, 239, 172) : t.accent_bright,
                 px + pw - bw, y + 3.0f * sc, bw, 22.0f * sc, Gdiplus::StringAlignmentCenter);
    }
    y += 34.0f * sc;
    {
        Gdiplus::Pen div(t.divider, 1.0f);
        g.DrawLine(&div, px, y, px + pw, y);
    }
    y += 10.0f * sc;

    entry_x_ = out.x + pad;
    entry_w_ = out.width - 2 * pad;
    entry_h_ = row_h;
    rows_y_ = out.y + static_cast<int>(y);

    if (n == 0) {
        draw_str(g, "No cheats found. Add cheats in Launcher -> Cheats tab.", row_f, t.muted, px + 8.0f * sc, y, pw - 16.0f * sc, static_cast<float>(row_h), Gdiplus::StringAlignmentCenter);
        y += static_cast<float>(row_h);
    } else {
        const float list_start_y = y;
        const float row_w = pw - (n > shown ? 12.0f * sc : 0.0f);
        for (int r = 0; r < shown; ++r) {
            const int idx = top_ + r;
            const Values::CheatRow &row = values.cheat_rows[idx];
            const bool lit = idx == selected_;
            const float ry = y;
            const float rh = static_cast<float>(row_h);
            if (lit) {
                fill_round_rect(g, px, ry + 1.5f, row_w, rh - 3.0f, 7.0f, t.bar_fill_a, t.bar_border, 1.0f);
            } else if ((idx % 2) == 1) {
                fill_round_rect(g, px, ry + 1.5f, row_w, rh - 3.0f, 7.0f, Gdiplus::Color(32, 255, 255, 255), Gdiplus::Color(0, 0, 0, 0));
            }
            draw_str(g, row.name, lit ? bold_f : row_f, lit ? Gdiplus::Color(255, 255, 255, 255) : t.text,
                     px + 12.0f * sc, ry, row_w - 72.0f * sc, rh, Gdiplus::StringAlignmentNear);

            const float tw = 44.0f * sc;
            const float th = 22.0f * sc;
            const float tx = px + row_w - tw - 10.0f * sc;
            const float ty = ry + (rh - th) * 0.5f;
            draw_toggle_pill(g, tx, ty, tw, th, row.enabled, t);
            y += rh;
        }
        draw_scrollbar(g, px + pw - 6.0f * sc, list_start_y + 2.0f, shown * static_cast<float>(row_h) - 4.0f, n, shown, top_, t);
    }

    y += 10.0f * sc;
    footer_y_ = out.y + static_cast<int>(y);
    {
        const bool lit = selected_ == n;
        const float rh = static_cast<float>(row_h);
        if (lit) fill_round_rect(g, px, y + 1.5f, pw, rh - 3.0f, 7.0f, t.bar_fill_a, t.bar_border, 1.0f);
        draw_str(g, "Back to Quick Menu", lit ? bold_f : row_f, lit ? Gdiplus::Color(255, 255, 255, 255) : t.text,
                 px + 12.0f * sc, y, pw - 24.0f * sc, rh, Gdiplus::StringAlignmentNear);
        y += rh;
    }

    y += 8.0f * sc;
    {
        Gdiplus::Pen div(t.divider, 1.0f);
        g.DrawLine(&div, px, y, px + pw, y);
    }
    y += 8.0f * sc;
    draw_str(g, "Enter/Left/Right/Click: Toggle   |   Esc/Circle: Back", hint_f, t.muted, px, y, pw, 20.0f * sc, Gdiplus::StringAlignmentCenter);
    copy_argb_to_rgba(bmp, out.width, out.height, out);
#else
    static const std::string kTitleText = "Cheats", kHint = "Enter/Click: toggle   Esc/Circle: back";
    const int pad = 8, bar_h = 14, bar_pad = 5, cols = 52;
    const int rows = std::max(1, shown);
    const int units_w = 2 * pad + 2 * bar_pad + cols * 6;
    const int units_h = pad + 8 + 12 + rows * bar_h + 3 + bar_h + 11 + 8 + pad;
    const int s = std::clamp(std::min(window_height * 4 / 5 / units_h, window_width * 23 / 25 / units_w), 1, 6);
    out.width = units_w * s;
    out.height = units_h * s;
    out.x = std::max(0, (window_width - out.width) / 2);
    out.y = std::max(0, (window_height - out.height) / 2);
    out.rgba.assign(static_cast<std::size_t>(out.width) * out.height, kPanel);
    Canvas c{out};
    const int frame = std::max(1, s / 2);
    c.fill(0, 0, out.width, frame, kFrame);
    c.fill(0, out.height - frame, out.width, frame, kFrame);
    c.fill(0, 0, frame, out.height, kFrame);
    c.fill(out.width - frame, 0, frame, out.height, kFrame);
    const int text_x = (pad + bar_pad) * s, inner_w = out.width - 2 * pad * s;
    int y = pad * s;
    c.text(text_x, y, s, kTitleText, kTitle);
    y += 14 * s;
    c.fill(pad * s, y, inner_w, frame, kFrame);
    y += 6 * s;
    entry_x_ = out.x + pad * s;
    entry_w_ = inner_w;
    entry_h_ = bar_h * s;
    rows_y_ = out.y + y;
    for (int r = 0; r < shown; ++r) {
        const int idx = top_ + r;
        const bool lit = idx == selected_;
        if (lit) c.fill(pad * s, y, inner_w, bar_h * s, kBar);
        const std::string line = values.cheat_rows[idx].name + (values.cheat_rows[idx].enabled ? "  [ON]" : "  [OFF]");
        c.text(text_x, y + 3 * s, s, line, lit ? kBarText : kText);
        y += bar_h * s;
    }
    if (n == 0) y += bar_h * s;
    y += 3 * s;
    footer_y_ = out.y + y;
    if (selected_ == n) c.fill(pad * s, y, inner_w, bar_h * s, kBar);
    c.text(text_x, y + 3 * s, s, "Back", selected_ == n ? kBarText : kText);
    y += bar_h * s + 5 * s;
    c.fill(pad * s, y, inner_w, frame, kFrame);
    y += 6 * s;
    c.text(text_x, y, s, kHint, kDim);
#endif
}

void Menu::draw(int window_width, int window_height, const Values &values, Picture &out) {
    if (page_ == Page::keys) {
        draw_keys(window_width, window_height, values, out);
        return;
    }
    if (page_ == Page::cheats) {
        draw_cheats(window_width, window_height, values, out);
        return;
    }

#ifdef _WIN32
    ensure_gdiplus();
    const float sc = std::clamp(std::min(static_cast<float>(window_height) / 690.0f, static_cast<float>(window_width) / 960.0f), 0.72f, 1.85f);
    const int pad = static_cast<int>(20.0f * sc);
    const int hdr_h = static_cast<int>(56.0f * sc);
    const int row_h = static_cast<int>(33.0f * sc);
    const int sec_h = static_cast<int>(20.0f * sc);
    const int sec_gap = static_cast<int>(6.0f * sc);
    const int foot_h = static_cast<int>(38.0f * sc);

    // 3 section headers (at rows 0, 3, 8) + small separator before Quit (row 11)
    const int total_sec = 3 * sec_h + 2 * sec_gap + static_cast<int>(8.0f * sc);
    out.width = std::clamp(static_cast<int>(560.0f * sc), 360, std::max(360, window_width - 32));
    out.height = pad + hdr_h + total_sec + kEntries * row_h + foot_h + pad;
    out.x = std::max(0, (window_width - out.width) / 2);
    out.y = std::max(0, (window_height - out.height) / 2);

    Gdiplus::Bitmap bmp(out.width, out.height, PixelFormat32bppARGB);
    Gdiplus::Graphics g(&bmp);
    const Theme t;
    paint_panel_shell(g, out.width, out.height, t);

    Gdiplus::FontFamily segoe(L"Segoe UI");
    Gdiplus::Font title_f(&segoe, 17.5f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    Gdiplus::Font sub_f(&segoe, 10.8f * sc, Gdiplus::FontStyleRegular, Gdiplus::UnitPixel);
    Gdiplus::Font sec_f(&segoe, 9.8f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    Gdiplus::Font row_f(&segoe, 13.0f * sc, Gdiplus::FontStyleRegular, Gdiplus::UnitPixel);
    Gdiplus::Font bold_f(&segoe, 13.0f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    Gdiplus::Font small_f(&segoe, 10.8f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    Gdiplus::Font hint_f(&segoe, 10.6f * sc, Gdiplus::FontStyleRegular, Gdiplus::UnitPixel);

    const float px = static_cast<float>(pad);
    const float pw = static_cast<float>(out.width - 2 * pad);
    float y = static_cast<float>(pad + 2);

    draw_str(g, "Quick Menu", title_f, t.title, px, y, pw * 0.65f, 24.0f * sc, Gdiplus::StringAlignmentNear);
    draw_str(g, "Game paused  •  F1 or Esc to resume", sub_f, t.subtitle, px, y + 23.0f * sc, pw * 0.72f, 16.0f * sc, Gdiplus::StringAlignmentNear);
    const float p_w = 74.0f * sc;
    fill_round_rect(g, px + pw - p_w, y + 4.0f * sc, p_w, 22.0f * sc, 11.0f, t.badge_bg, t.accent_b, 1.1f);
    draw_str(g, "PAUSED", small_f, t.section, px + pw - p_w, y + 4.0f * sc, p_w, 22.0f * sc, Gdiplus::StringAlignmentCenter);

    y += 45.0f * sc;
    {
        Gdiplus::Pen div(t.divider, 1.0f);
        g.DrawLine(&div, px, y, px + pw, y);
    }
    y += 9.0f * sc;

    entry_x_ = out.x + pad;
    entry_y_ = out.y + static_cast<int>(y);
    entry_w_ = out.width - 2 * pad;
    entry_h_ = row_h;

    const auto draw_section = [&](const char *name) {
        draw_str(g, name, sec_f, t.section, px + 6.0f * sc, y, pw - 12.0f * sc, static_cast<float>(sec_h), Gdiplus::StringAlignmentNear);
        y += static_cast<float>(sec_h);
    };

    for (int i = 0; i < kEntries; ++i) {
        if (i == 0) draw_section("SESSION");
        else if (i == 3) { y += static_cast<float>(sec_gap); draw_section("DISPLAY & PICTURE"); }
        else if (i == 8) { y += static_cast<float>(sec_gap); draw_section("CONTROLS & EXTRAS"); }
        else if (i == kEntries - 1) {
            y += 4.0f * sc;
            Gdiplus::Pen sdiv(Gdiplus::Color(110, 72, 88, 124), 1.0f);
            g.DrawLine(&sdiv, px + 6.0f * sc, y, px + pw - 6.0f * sc, y);
            y += 4.0f * sc;
        }

        main_row_y_[i] = out.y + static_cast<int>(y);
        const RowContent r = build_row(i, values, quit_armed_);
        const bool lit = i == selected_;
        const float ry = y;
        const float rh = static_cast<float>(row_h);

        if (lit) {
            Gdiplus::GraphicsPath rpath;
            add_round_rect(rpath, px, ry + 1.5f, pw, rh - 3.0f, 7.0f);
            if (r.is_danger) {
                Gdiplus::SolidBrush br(t.danger_fill);
                g.FillPath(&br, &rpath);
                Gdiplus::Pen pen(t.danger_border, 1.0f);
                g.DrawPath(&pen, &rpath);
            } else {
                Gdiplus::LinearGradientBrush br(Gdiplus::PointF(px, ry), Gdiplus::PointF(px + pw, ry), t.bar_fill_a, t.bar_fill_b);
                g.FillPath(&br, &rpath);
                Gdiplus::Pen pen(t.bar_border, 1.0f);
                g.DrawPath(&pen, &rpath);
            }
            fill_round_rect(g, px + 4.0f, ry + 7.0f * sc, 3.0f * sc, rh - 14.0f * sc, 1.5f,
                            r.is_danger ? Gdiplus::Color(255, 254, 202, 202) : t.accent_b, Gdiplus::Color(0, 0, 0, 0));
        }

        const Gdiplus::Color fg = lit ? Gdiplus::Color(255, 255, 255, 255) : (r.is_danger ? t.danger_border : t.text);
        const float left_w = r.value.empty() ? pw - 60.0f * sc : pw * 0.44f;
        draw_str(g, r.label, lit ? bold_f : row_f, fg, px + 14.0f * sc, ry, left_w, rh, Gdiplus::StringAlignmentNear);

        float right_edge = px + pw - 8.0f * sc;
        if (!r.hotkey.empty()) {
            const float kw = std::max(32.0f * sc, measure_str_w(g, r.hotkey, small_f) + 14.0f * sc);
            const float kx = right_edge - kw;
            fill_round_rect(g, kx, ry + 6.0f * sc, kw, rh - 12.0f * sc, 5.0f,
                            lit ? t.key_bg_lit : t.key_bg, lit ? Gdiplus::Color(0, 0, 0, 0) : t.key_border, 1.0f);
            draw_str(g, r.hotkey, small_f, lit ? Gdiplus::Color(255, 255, 255, 255) : t.muted, kx, ry, kw, rh, Gdiplus::StringAlignmentCenter);
            right_edge = kx - 8.0f * sc;
        }

        if (!r.value.empty()) {
            const float vw = std::min(right_edge - (px + pw * 0.43f), std::max(76.0f * sc, measure_str_w(g, r.value, row_f) + 20.0f * sc));
            const float vx = right_edge - vw;
            fill_round_rect(g, vx, ry + 5.0f * sc, vw, rh - 10.0f * sc, 6.0f,
                            lit ? t.key_bg_lit : t.val_pill, Gdiplus::Color(0, 0, 0, 0));
            const Gdiplus::Color vc = lit ? Gdiplus::Color(255, 255, 255, 255) : (r.is_subtle ? t.muted : t.accent_bright);
            draw_str(g, r.value, lit ? bold_f : row_f, vc, vx + 4.0f, ry, vw - 8.0f, rh, Gdiplus::StringAlignmentCenter);
        }
        y += rh;
    }

    y += 10.0f * sc;
    {
        Gdiplus::Pen div(t.divider, 1.0f);
        g.DrawLine(&div, px, y, px + pw, y);
    }
    y += 8.0f * sc;
    draw_str(g, "Left/Right: Change   •   Enter/Cross: Select   •   F1/Esc/Circle: Resume", hint_f, t.muted, px, y, pw, 20.0f * sc, Gdiplus::StringAlignmentCenter);

    copy_argb_to_rgba(bmp, out.width, out.height, out);
#else
    static const std::string kTitleText = "Quick Menu - PAUSED", kHint = "Enter/Cross: OK   F1/Esc/Circle: back";
    std::string lines[kEntries];
    std::size_t chars = std::max(kTitleText.size(), kHint.size());
    for (int i = 0; i < kEntries; ++i) {
        const RowContent r = build_row(i, values, quit_armed_);
        lines[i] = r.value.empty() ? r.label : (r.label + ": " + r.value);
        chars = std::max(chars, lines[i].size() + 6);
    }
    const int pad = 8, bar_h = 14, bar_pad = 5;
    const int units_w = 2 * pad + 2 * bar_pad + static_cast<int>(chars) * 6;
    const int units_h = pad + 8 + 12 + kEntries * bar_h + 11 + 8 + pad;
    const int s = std::clamp(std::min(window_height * 4 / 5 / units_h, window_width * 23 / 25 / units_w), 1, 6);
    out.width = units_w * s;
    out.height = units_h * s;
    out.x = std::max(0, (window_width - out.width) / 2);
    out.y = std::max(0, (window_height - out.height) / 2);
    out.rgba.assign(static_cast<std::size_t>(out.width) * out.height, kPanel);
    Canvas c{out};
    const int frame = std::max(1, s / 2);
    c.fill(0, 0, out.width, frame, kFrame);
    c.fill(0, out.height - frame, out.width, frame, kFrame);
    c.fill(0, 0, frame, out.height, kFrame);
    c.fill(out.width - frame, 0, frame, out.height, kFrame);
    int y = pad * s;
    c.text((pad + bar_pad) * s, y, s, kTitleText, kTitle);
    y += 14 * s;
    c.fill(pad * s, y, out.width - 2 * pad * s, frame, kFrame);
    y += 6 * s;
    entry_x_ = out.x + pad * s;
    entry_y_ = out.y + y;
    entry_w_ = out.width - 2 * pad * s;
    entry_h_ = bar_h * s;
    for (int i = 0; i < kEntries; ++i) {
        const bool lit = i == selected_;
        if (lit) c.fill(pad * s, y, out.width - 2 * pad * s, bar_h * s, kBar);
        c.text((pad + bar_pad) * s, y + 3 * s, s, lines[i], lit ? kBarText : kText);
        const std::string key = kKeys[i];
        c.text(out.width - (pad + bar_pad) * s - static_cast<int>(key.size()) * 6 * s + s, y + 3 * s, s, key, lit ? kBarDim : kDim);
        y += bar_h * s;
    }
    y += 5 * s;
    c.fill(pad * s, y, out.width - 2 * pad * s, frame, kFrame);
    y += 6 * s;
    c.text((pad + bar_pad) * s, y, s, kHint, kDim);
#endif
}

void Menu::draw_note(int window_width, int window_height, const std::string &text, Picture &out) {
#ifdef _WIN32
    ensure_gdiplus();
    const float sc = std::clamp(static_cast<float>(window_height) / 720.0f, 0.75f, 1.85f);
    Gdiplus::Bitmap probe(1, 1, PixelFormat32bppARGB);
    Gdiplus::Graphics gp(&probe);
    Gdiplus::FontFamily segoe(L"Segoe UI");
    Gdiplus::Font f(&segoe, 13.5f * sc, Gdiplus::FontStyleBold, Gdiplus::UnitPixel);
    const float tw = measure_str_w(gp, text, f);
    out.width = std::clamp(static_cast<int>(tw + 36.0f * sc), static_cast<int>(120.0f * sc), std::max(120, window_width - 32));
    out.height = static_cast<int>(36.0f * sc);
    out.x = std::max(0, (window_width - out.width) / 2);
    out.y = std::max(0, window_height / 22);

    Gdiplus::Bitmap bmp(out.width, out.height, PixelFormat32bppARGB);
    Gdiplus::Graphics g(&bmp);
    g.SetSmoothingMode(Gdiplus::SmoothingModeAntiAlias);
    g.SetTextRenderingHint(Gdiplus::TextRenderingHintAntiAliasGridFit);
    g.Clear(Gdiplus::Color(0, 0, 0, 0));
    const Theme t;
    fill_round_rect(g, 1.0f, 1.0f, static_cast<float>(out.width - 2), static_cast<float>(out.height - 2), 10.0f, t.bg_top, t.accent_b, 1.4f);
    draw_str(g, text, f, t.title, 8.0f, 0.0f, static_cast<float>(out.width - 16), static_cast<float>(out.height), Gdiplus::StringAlignmentCenter);
    copy_argb_to_rgba(bmp, out.width, out.height, out);
#else
    const int pad = 5;
    const int units_w = 2 * pad + static_cast<int>(text.size()) * 6, units_h = 2 * pad + 8;
    const int s = std::clamp(std::min(window_height / 240, window_width * 9 / 10 / units_w), 1, 6);
    out.width = units_w * s;
    out.height = units_h * s;
    out.x = std::max(0, (window_width - out.width) / 2);
    out.y = std::max(0, window_height / 20);
    out.rgba.assign(static_cast<std::size_t>(out.width) * out.height, kPanel);
    Canvas c{out};
    const int frame = std::max(1, s / 2);
    c.fill(0, 0, out.width, frame, kFrame);
    c.fill(0, out.height - frame, out.width, frame, kFrame);
    c.fill(0, 0, frame, out.height, kFrame);
    c.fill(out.width - frame, 0, frame, out.height, kFrame);
    c.text(pad * s, pad * s, s, text, kTitle);
#endif
}

}  // namespace quickmenu
