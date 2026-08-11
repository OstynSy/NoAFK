import tkinter as tk
from tkinter import ttk
import ctypes
import threading
import time
import sys
import os
import math
import subprocess
from datetime import datetime

# Automatic start defaults
DEFAULT_AUTO_START_ENABLED = True
DEFAULT_AUTO_START_HOUR = 8
DEFAULT_AUTO_START_MINUTE = 45

WINDOW_WIDTH = 360


def get_base_dir():
    """Directory the app is running from, whether frozen or run as a script."""
    if getattr(sys, "frozen", False):
        return os.path.dirname(os.path.abspath(sys.executable))
    return os.path.dirname(os.path.abspath(__file__))


def find_repo_dir():
    """Nearest parent directory containing a .git folder, or None."""
    current = get_base_dir()
    while True:
        if os.path.isdir(os.path.join(current, ".git")):
            return current
        parent = os.path.dirname(current)
        if parent == current:
            return None
        current = parent


def first_line(text):
    """First non-empty line of command output, trimmed for display."""
    for line in (text or "").splitlines():
        line = line.strip()
        if line:
            return line[:80]
    return ""


def get_settings_path():
    """Location of the persisted user settings file."""
    appdata = os.environ.get("APPDATA")
    if appdata:
        base_dir = os.path.join(appdata, "Leo")
    else:
        base_dir = os.path.join(os.path.expanduser("~"), ".leo")
    return os.path.join(base_dir, "settings.cfg")


def parse_time(value):
    """Parse 'HH:MM' into an (hour, minute) tuple, or None if invalid."""
    try:
        hour_str, _, minute_str = str(value).strip().partition(":")
        hour = int(hour_str)
        minute = int(minute_str)
    except (ValueError, AttributeError):
        return None
    if 0 <= hour <= 23 and 0 <= minute <= 59:
        return hour, minute
    return None


def load_settings():
    """Read settings from disk, falling back to defaults for anything missing."""
    settings = {
        "auto_start_enabled": DEFAULT_AUTO_START_ENABLED,
        "auto_start_hour": DEFAULT_AUTO_START_HOUR,
        "auto_start_minute": DEFAULT_AUTO_START_MINUTE,
    }
    try:
        with open(get_settings_path(), "r", encoding="utf-8") as fh:
            for line in fh:
                line = line.strip()
                if not line or line.startswith("#") or "=" not in line:
                    continue
                key, _, value = line.partition("=")
                key = key.strip()
                value = value.strip()
                if key == "auto_start_enabled":
                    settings["auto_start_enabled"] = value.lower() in ("1", "true", "yes", "on")
                elif key == "auto_start_time":
                    parsed = parse_time(value)
                    if parsed:
                        settings["auto_start_hour"], settings["auto_start_minute"] = parsed
    except OSError:
        pass
    return settings


def save_settings(settings):
    """Persist settings to disk; failures are non-fatal."""
    path = get_settings_path()
    try:
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as fh:
            fh.write("# Leo settings\n")
            fh.write("auto_start_enabled={}\n".format(
                "true" if settings["auto_start_enabled"] else "false"))
            fh.write("auto_start_time={:02d}:{:02d}\n".format(
                settings["auto_start_hour"], settings["auto_start_minute"]))
    except OSError as e:
        print(f"Error saving settings: {e}", file=sys.stderr)


# Color Palette (Catppuccin Mocha inspired)
COLOR_BG = "#1e1e2e"          # Base background
COLOR_CARD = "#181825"        # Card background
COLOR_TEXT = "#cdd6f4"        # Main text
COLOR_TEXT_MUTED = "#a6adc8"  # Secondary text
COLOR_PRIMARY = "#b4befe"     # Lavender accent
COLOR_SUCCESS = "#a6e3a1"     # Vibrant Green (Active)
COLOR_DANGER = "#f38ba8"      # Soft Red (Inactive)
COLOR_SURFACE = "#313244"     # Dark button face / inactive border
COLOR_SURFACE_HOVER = "#45475a"

class LeoApp:
    def __init__(self, root):
        self.root = root
        self.root.title("Leo - Connection Monitor")
        self.root.resizable(False, False)
        self.root.configure(bg=COLOR_BG)

        # Application state
        self.is_active = False
        self.state = "idle"  # idle, waiting, jiggling
        self.time_left = 0
        self.thread = None
        self.stop_event = threading.Event()
        self.pulse_phase = 0
        self.jitter_direction = 1

        # Automatic start settings
        self.settings = load_settings()
        self.auto_start_var = tk.BooleanVar(value=self.settings["auto_start_enabled"])
        self.hour_var = tk.StringVar(value="{:02d}".format(self.settings["auto_start_hour"]))
        self.minute_var = tk.StringVar(value="{:02d}".format(self.settings["auto_start_minute"]))
        self._last_schedule_check = datetime.now()

        # The scheduled start card stays hidden until the title is double clicked
        self.auto_card_visible = False
        self.update_in_progress = False

        # Configure window icon/style
        self.setup_styles()
        self._icon_img = self._load_icon()
        self.build_ui()
        self.fit_window_height()
        if self._icon_img:
            self.root.wm_iconphoto(True, self._icon_img)

        # React to setting changes once the widgets exist
        self.auto_start_var.trace_add("write", self.on_settings_changed)
        self.hour_var.trace_add("write", self.on_settings_changed)
        self.minute_var.trace_add("write", self.on_settings_changed)

        # Watch the clock for the scheduled automatic start
        self.check_auto_start()

        # Handle window closing cleanly
        self.root.protocol("WM_DELETE_WINDOW", self.on_closing)

    def setup_styles(self):
        style = ttk.Style()
        style.theme_use("clam")
        style.configure(".", background=COLOR_BG, foreground=COLOR_TEXT)
        style.configure("TFrame", background=COLOR_BG)
        style.configure("Card.TFrame", background=COLOR_CARD, relief="flat")

    def _load_icon(self):
        try:
            base_dir = sys._MEIPASS if getattr(sys, 'frozen', False) else os.path.dirname(os.path.abspath(__file__))
            return tk.PhotoImage(file=os.path.join(base_dir, "icon.png"))
        except Exception:
            return None

    def build_ui(self):
        # Header Section
        header_frame = ttk.Frame(self.root, padding=(20, 15, 20, 5))
        header_frame.pack(fill="x")

        if self._icon_img:
            factor = max(1, self._icon_img.width() // 60)
            icon_small = self._icon_img.subsample(factor, factor)
            icon_lbl = tk.Label(header_frame, image=icon_small, bg=COLOR_BG)
            icon_lbl._img_ref = icon_small
            icon_lbl.pack()

        title_lbl = tk.Label(
            header_frame,
            text="LEO",
            font=("Segoe UI", 18, "bold"),
            bg=COLOR_BG,
            fg=COLOR_PRIMARY
        )
        title_lbl.pack()

        subtitle_lbl = tk.Label(
            header_frame,
            text="Real-time network connection monitoring",
            font=("Segoe UI", 9),
            bg=COLOR_BG,
            fg=COLOR_TEXT_MUTED
        )
        subtitle_lbl.pack(pady=(2, 0))

        # Double clicking the title reveals the hidden scheduled start settings
        title_lbl.bind("<Double-Button-1>", self.toggle_auto_start_card)
        if self._icon_img:
            icon_lbl.bind("<Double-Button-1>", self.toggle_auto_start_card)

        # Main Central Control Button (Canvas-based custom circular button)
        btn_frame = ttk.Frame(self.root, padding=10)
        btn_frame.pack(expand=True)

        self.btn_canvas = tk.Canvas(
            btn_frame, 
            width=160, 
            height=160, 
            bg=COLOR_BG, 
            highlightthickness=0,
            cursor="hand2"
        )
        self.btn_canvas.pack()

        # Draw the initial toggle button
        self.draw_button(hover=False)

        # Bind events for the canvas button
        self.btn_canvas.bind("<Button-1>", self.on_button_click)
        self.btn_canvas.bind("<Enter>", lambda e: self.draw_button(hover=True))
        self.btn_canvas.bind("<Leave>", lambda e: self.draw_button(hover=False))

        # Update Section (packed first so it sits at the very bottom)
        self.build_update_row()

        # Auto-Start Settings Section (hidden by default, sits above the update row)
        self.build_auto_start_card()

        # Info Card Section
        card_frame = ttk.Frame(self.root, padding=(20, 10, 20, 10))
        card_frame.pack(fill="x", side="bottom")

        # Inner container for padding / background
        inner_card = tk.Frame(
            card_frame, 
            bg=COLOR_CARD, 
            bd=0, 
            padx=15, 
            pady=15
        )
        inner_card.pack(fill="both", expand=True)

        # Apply slight round border feeling with labels
        status_title = tk.Label(
            inner_card,
            text="CONNECTION STATUS",
            font=("Segoe UI", 9, "bold"),
            bg=COLOR_CARD,
            fg=COLOR_TEXT_MUTED
        )
        status_title.pack(anchor="w")

        self.status_lbl = tk.Label(
            inner_card,
            text="Standby",
            font=("Segoe UI", 16, "bold"),
            bg=COLOR_CARD,
            fg=COLOR_DANGER
        )
        self.status_lbl.pack(anchor="w", pady=(2, 8))

        # Divider line
        divider = tk.Frame(inner_card, height=1, bg=COLOR_SURFACE)
        divider.pack(fill="x", pady=5)

        # Settings display / timer details
        details_frame = tk.Frame(inner_card, bg=COLOR_CARD)
        details_frame.pack(fill="x", pady=(5, 0))

        # Settings
        cfg_lbl = tk.Label(
            details_frame,
            text="Poll: 60s  |  Ping: 10s",
            font=("Segoe UI", 9),
            bg=COLOR_CARD,
            fg=COLOR_TEXT_MUTED
        )
        cfg_lbl.pack(side="left")

        # Timer countdown label
        self.timer_lbl = tk.Label(
            details_frame, 
            text="--", 
            font=("Segoe UI", 10, "bold"), 
            bg=COLOR_CARD, 
            fg=COLOR_PRIMARY
        )
        self.timer_lbl.pack(side="right")

        # Start animation updater for state-specific visual feedback (like pulsing glow)
        self.update_pulse_animation()

    def build_update_row(self):
        """Row with the settings and update buttons plus the last update result."""
        update_frame = ttk.Frame(self.root, padding=(20, 0, 20, 15))
        update_frame.pack(fill="x", side="bottom")
        self.update_frame = update_frame

        buttons_row = tk.Frame(update_frame, bg=COLOR_BG)
        buttons_row.pack(fill="x")

        self.update_btn = tk.Button(
            buttons_row,
            text="Check for updates",
            font=("Segoe UI", 9),
            bg=COLOR_SURFACE,
            fg=COLOR_TEXT,
            activebackground=COLOR_SURFACE_HOVER,
            activeforeground=COLOR_TEXT,
            disabledforeground=COLOR_TEXT_MUTED,
            relief="flat",
            bd=0,
            padx=12,
            pady=6,
            highlightthickness=0,
            cursor="hand2",
            command=self.check_for_updates
        )
        self.update_btn.pack(side="left")

        self.settings_btn = tk.Button(
            buttons_row,
            text="Settings",
            font=("Segoe UI", 9),
            bg=COLOR_SURFACE,
            fg=COLOR_TEXT,
            activebackground=COLOR_SURFACE_HOVER,
            activeforeground=COLOR_TEXT,
            relief="flat",
            bd=0,
            padx=12,
            pady=6,
            highlightthickness=0,
            cursor="hand2",
            command=self.toggle_auto_start_card
        )
        self.settings_btn.pack(side="left", padx=(8, 0))

        self.update_status_lbl = tk.Label(
            update_frame,
            text="",
            font=("Segoe UI", 8),
            bg=COLOR_BG,
            fg=COLOR_TEXT_MUTED,
            anchor="w",
            justify="left",
            wraplength=320
        )
        self.update_status_lbl.pack(fill="x", pady=(6, 0))

    def check_for_updates(self):
        """Pull the latest revision from the git remote, off the UI thread."""
        if self.update_in_progress:
            return

        self.update_in_progress = True
        self.update_btn.configure(state="disabled", text="Checking...")
        self.update_status_lbl.configure(text="Contacting remote...", fg=COLOR_TEXT_MUTED)

        threading.Thread(target=self.run_update, daemon=True).start()

    def run_update(self):
        """Background worker performing the actual git pull."""
        repo_dir = find_repo_dir()
        if not repo_dir:
            self.root.after(0, self.finish_update, "No repository found", COLOR_DANGER)
            return

        # Hide the console window that git would otherwise flash on Windows
        creation_flags = getattr(subprocess, "CREATE_NO_WINDOW", 0)

        try:
            result = subprocess.run(
                ["git", "pull", "--ff-only"],
                cwd=repo_dir,
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
                universal_newlines=True,
                timeout=120,
                creationflags=creation_flags
            )
        except FileNotFoundError:
            self.root.after(0, self.finish_update, "Git is not installed", COLOR_DANGER)
            return
        except subprocess.TimeoutExpired:
            self.root.after(0, self.finish_update, "Update timed out", COLOR_DANGER)
            return
        except OSError as e:
            self.root.after(0, self.finish_update, f"Update failed: {e}", COLOR_DANGER)
            return

        if result.returncode != 0:
            message = first_line(result.stderr) or first_line(result.stdout) or "Update failed"
            self.root.after(0, self.finish_update, message, COLOR_DANGER)
        elif "up to date" in result.stdout.lower():
            self.root.after(0, self.finish_update, "Already up to date", COLOR_SUCCESS)
        else:
            self.root.after(0, self.finish_update, "Updated - restart to apply", COLOR_SUCCESS)

    def finish_update(self, message, color):
        """Report the outcome of an update attempt back on the UI thread."""
        self.update_in_progress = False
        self.update_btn.configure(state="normal", text="Check for updates")
        self.update_status_lbl.configure(text=message, fg=color)
        # A long message wraps onto a second line, so refit the fixed size window
        self.fit_window_height()

    def toggle_auto_start_card(self, _event=None):
        """Show or hide the scheduled start settings (hidden by default)."""
        if self.auto_card_visible:
            self.auto_frame.pack_forget()
            self.auto_card_visible = False
        else:
            # Packed after the update row so it lands directly above it
            self.auto_frame.pack(fill="x", side="bottom", after=self.update_frame)
            self.auto_card_visible = True

        self.settings_btn.configure(text="Hide settings" if self.auto_card_visible else "Settings")
        self.fit_window_height()

    def fit_window_height(self):
        """Resize the fixed-width window to exactly fit the visible sections."""
        self.root.update_idletasks()
        self.root.geometry("{}x{}".format(WINDOW_WIDTH, self.root.winfo_reqheight()))

    def build_auto_start_card(self):
        """Card holding the scheduled automatic start settings."""
        auto_frame = ttk.Frame(self.root, padding=(20, 0, 20, 20))
        self.auto_frame = auto_frame

        inner_card = tk.Frame(auto_frame, bg=COLOR_CARD, bd=0, padx=15, pady=15)
        inner_card.pack(fill="both", expand=True)

        # Header row: title + enable toggle
        header_row = tk.Frame(inner_card, bg=COLOR_CARD)
        header_row.pack(fill="x")

        auto_title = tk.Label(
            header_row,
            text="SCHEDULED START",
            font=("Segoe UI", 9, "bold"),
            bg=COLOR_CARD,
            fg=COLOR_TEXT_MUTED
        )
        auto_title.pack(side="left")

        enable_chk = tk.Checkbutton(
            header_row,
            text="Enabled",
            variable=self.auto_start_var,
            font=("Segoe UI", 9),
            bg=COLOR_CARD,
            fg=COLOR_TEXT,
            activebackground=COLOR_CARD,
            activeforeground=COLOR_TEXT,
            selectcolor=COLOR_SURFACE,
            highlightthickness=0,
            bd=0,
            cursor="hand2"
        )
        enable_chk.pack(side="right")

        # Time picker row
        time_row = tk.Frame(inner_card, bg=COLOR_CARD)
        time_row.pack(fill="x", pady=(8, 0))

        time_lbl = tk.Label(
            time_row,
            text="Start at",
            font=("Segoe UI", 9),
            bg=COLOR_CARD,
            fg=COLOR_TEXT_MUTED
        )
        time_lbl.pack(side="left")

        vcmd = (self.root.register(self._validate_time_part), "%P")

        spin_opts = dict(
            width=3,
            font=("Segoe UI", 11, "bold"),
            bg=COLOR_SURFACE,
            fg=COLOR_TEXT,
            buttonbackground=COLOR_SURFACE,
            readonlybackground=COLOR_SURFACE,
            insertbackground=COLOR_TEXT,
            highlightthickness=0,
            relief="flat",
            justify="center",
            validate="key",
            validatecommand=vcmd
        )

        self.hour_spin = tk.Spinbox(
            time_row, from_=0, to=23, wrap=True, format="%02.0f",
            textvariable=self.hour_var, **spin_opts
        )
        self.hour_spin.pack(side="left", padx=(8, 0))

        colon_lbl = tk.Label(
            time_row,
            text=":",
            font=("Segoe UI", 11, "bold"),
            bg=COLOR_CARD,
            fg=COLOR_TEXT
        )
        colon_lbl.pack(side="left", padx=2)

        self.minute_spin = tk.Spinbox(
            time_row, from_=0, to=59, wrap=True, format="%02.0f",
            textvariable=self.minute_var, **spin_opts
        )
        self.minute_spin.pack(side="left")

        hint_lbl = tk.Label(
            time_row,
            text="(24h)",
            font=("Segoe UI", 8),
            bg=COLOR_CARD,
            fg=COLOR_TEXT_MUTED
        )
        hint_lbl.pack(side="left", padx=(6, 0))

        # Human readable summary of the next scheduled start
        self.auto_status_lbl = tk.Label(
            inner_card,
            text="",
            font=("Segoe UI", 9),
            bg=COLOR_CARD,
            fg=COLOR_TEXT_MUTED,
            anchor="w"
        )
        self.auto_status_lbl.pack(fill="x", pady=(8, 0))

        self.update_auto_start_hint()

    def _validate_time_part(self, proposed):
        """Allow only up to two digits inside the hour/minute boxes."""
        return proposed == "" or (proposed.isdigit() and len(proposed) <= 2)

    def get_auto_start_time(self):
        """Current hour/minute from the UI, or None while it is incomplete/invalid."""
        return parse_time("{}:{}".format(self.hour_var.get() or "", self.minute_var.get() or ""))

    def on_settings_changed(self, *_args):
        """Persist the auto-start settings whenever the user edits them."""
        parsed = self.get_auto_start_time()
        if parsed:
            self.settings["auto_start_hour"], self.settings["auto_start_minute"] = parsed
        self.settings["auto_start_enabled"] = bool(self.auto_start_var.get())
        save_settings(self.settings)
        self.update_auto_start_hint()

    def update_auto_start_hint(self):
        """Refresh the label describing when the next automatic start happens."""
        if not hasattr(self, "auto_status_lbl"):
            return

        parsed = self.get_auto_start_time()
        if not parsed:
            self.auto_status_lbl.configure(text="Enter a valid time (00:00 - 23:59)", fg=COLOR_DANGER)
            return

        hour, minute = parsed
        if not self.auto_start_var.get():
            self.auto_status_lbl.configure(text="Automatic start is off", fg=COLOR_TEXT_MUTED)
            return

        if self.is_active:
            self.auto_status_lbl.configure(text="Already running", fg=COLOR_SUCCESS)
            return

        now = datetime.now()
        scheduled = now.replace(hour=hour, minute=minute, second=0, microsecond=0)
        when = "today" if scheduled > now else "tomorrow"
        self.auto_status_lbl.configure(
            text="Starts automatically {} at {:02d}:{:02d}".format(when, hour, minute),
            fg=COLOR_PRIMARY
        )

    def check_auto_start(self):
        """Start automatically once the clock crosses the configured time."""
        now = datetime.now()
        last_check = self._last_schedule_check
        self._last_schedule_check = now

        parsed = self.get_auto_start_time()
        if parsed and self.auto_start_var.get() and not self.is_active:
            hour, minute = parsed
            scheduled = now.replace(hour=hour, minute=minute, second=0, microsecond=0)
            # Fire only when this tick crosses the scheduled moment, so a manual
            # stop right after an automatic start is not immediately undone.
            if last_check < scheduled <= now:
                self.start_prevention()

        self.update_auto_start_hint()
        self.root.after(1000, self.check_auto_start)

    def draw_button(self, hover=False):
        self.btn_canvas.delete("all")

        # Determine colors based on active state
        if self.is_active:
            # Active (running) state
            base_color = COLOR_SUCCESS if self.state == "jiggling" else COLOR_PRIMARY
            fill_color = COLOR_BG
            outline_color = base_color
            text_color = base_color
            if self.state == "waiting":
                text_str = f"{self.time_left}s"
                subtext_str = "STOP"
            else:
                text_str = "SYNCING"
                subtext_str = f"{self.time_left}s"
            
            # Subtle glow effect if active and hovering
            if hover:
                self.btn_canvas.create_oval(12, 12, 148, 148, fill="", outline=outline_color, width=8, tags="glow")
        else:
            # Inactive state
            fill_color = COLOR_BG
            outline_color = COLOR_SURFACE_HOVER if hover else COLOR_SURFACE
            text_color = COLOR_TEXT_MUTED if not hover else COLOR_TEXT
            text_str = "START"
            subtext_str = "OFF"
            
            if hover:
                self.btn_canvas.create_oval(15, 15, 145, 145, fill=COLOR_SURFACE, outline="", tags="bg")

        # Core outer circle
        self.btn_canvas.create_oval(20, 20, 140, 140, fill=fill_color, outline=outline_color, width=4, tags="circle")

        # Text in center
        self.btn_canvas.create_text(
            80, 72, 
            text=text_str, 
            fill=text_color, 
            font=("Segoe UI", 18, "bold"), 
            justify="center"
        )
        
        self.btn_canvas.create_text(
            80, 96, 
            text=subtext_str, 
            fill=COLOR_TEXT_MUTED if not self.is_active else outline_color, 
            font=("Segoe UI", 8, "bold"), 
            justify="center"
        )

    def on_button_click(self, event):
        if self.is_active:
            self.stop_prevention()
        else:
            self.start_prevention()

    def start_prevention(self):
        self.is_active = True
        self.stop_event.clear()
        self.state = "waiting"
        self.time_left = 60
        
        self.status_lbl.configure(text="Monitoring", fg=COLOR_PRIMARY)
        self.draw_button()
        self.update_auto_start_hint()

        # Start background jiggler thread
        self.thread = threading.Thread(target=self.jiggler_loop, daemon=True)
        self.thread.start()

    def stop_prevention(self):
        self.is_active = False
        self.stop_event.set()
        self.state = "idle"
        self.time_left = 0
        
        self.status_lbl.configure(text="Standby", fg=COLOR_DANGER)
        self.timer_lbl.configure(text="--", fg=COLOR_PRIMARY)
        self.draw_button()
        self.update_auto_start_hint()

    def move_mouse(self, dx, dy):
        """Native Windows API to move mouse relative to current position"""
        try:
            # MOUSEEVENTF_MOVE = 0x0001
            ctypes.windll.user32.mouse_event(0x0001, dx, dy, 0, 0)
        except Exception as e:
            print(f"Error executing mouse movement: {e}", file=sys.stderr)

    def jiggler_loop(self):
        while self.is_active and not self.stop_event.is_set():
            # Phase 1: Waiting interval (60 seconds)
            self.state = "waiting"
            self.time_left = 60
            
            while self.time_left > 0:
                if self.stop_event.is_set() or not self.is_active:
                    return
                # Update status safely on main thread
                self.root.after(0, self.update_ui_state, f"Next poll in {self.time_left}s", COLOR_PRIMARY, "Monitoring")
                self.stop_event.wait(1.0)
                self.time_left -= 1
                
            # Phase 2: Active mouse jiggling duration (10 seconds)
            self.state = "jiggling"
            self.time_left = 10
            
            # Redraw button to reflect jiggling color change (Success Green)
            self.root.after(0, self.draw_button)
            
            # Continuous smooth circular movement parameters
            R = 15
            f = 1.0       # 1 rotation per second
            dt = 0.02     # 20ms steps
            steps_per_sec = int(1.0 / dt)
            
            accumulated_x = 0
            accumulated_y = 0
            
            try:
                for sec in range(10):
                    if self.stop_event.is_set() or not self.is_active:
                        break
                    
                    self.time_left = 10 - sec
                    self.root.after(0, self.update_ui_state, f"Pinging ({self.time_left}s)", COLOR_SUCCESS, "Syncing...")
                    
                    for step in range(steps_per_sec):
                        if self.stop_event.is_set() or not self.is_active:
                            break
                        
                        # Total elapsed time in current jiggling phase
                        elapsed = (sec * steps_per_sec + step) * dt
                        
                        # Circular path starting at (0,0)
                        desired_x = R * (math.cos(2 * math.pi * f * elapsed) - 1)
                        desired_y = R * math.sin(2 * math.pi * f * elapsed)
                        
                        # Delta to move
                        step_x = int(round(desired_x)) - accumulated_x
                        step_y = int(round(desired_y)) - accumulated_y
                        
                        if step_x != 0 or step_y != 0:
                            self.move_mouse(step_x, step_y)
                            accumulated_x += step_x
                            accumulated_y += step_y
                            
                        self.stop_event.wait(dt)
            finally:
                # Restore mouse to exact starting position
                if accumulated_x != 0 or accumulated_y != 0:
                    self.move_mouse(-accumulated_x, -accumulated_y)
            
            # Reset button state color after active jiggle finishes
            self.root.after(0, self.draw_button)

    def update_ui_state(self, timer_text, status_color, status_text):
        if not self.is_active:
            return
        self.timer_lbl.configure(text=timer_text, fg=status_color)
        self.status_lbl.configure(text=status_text, fg=status_color)
        self.draw_button()

    def update_pulse_animation(self):
        """Animates a soft breathing glow pulse for the central button when active"""
        if self.is_active:
            self.pulse_phase = (self.pulse_phase + 1) % 20
            # Generate pulse offset (size change)
            offset = abs(10 - self.pulse_phase) / 2.0  # value between 0 and 5
            
            # Redraw elements with dynamic size/width on canvas
            base_color = COLOR_SUCCESS if self.state == "jiggling" else COLOR_PRIMARY
            self.btn_canvas.delete("pulse")
            
            # Draw pulsating outer ring
            self.btn_canvas.create_oval(
                20 - offset, 20 - offset, 
                140 + offset, 140 + offset, 
                fill="", 
                outline=base_color, 
                width=2, 
                tags="pulse"
            )

        # Run this visual update roughly 20 times per second (every 50ms)
        self.root.after(50, self.update_pulse_animation)

    def on_closing(self):
        self.stop_prevention()
        self.root.destroy()

if __name__ == "__main__":
    root = tk.Tk()
    app = LeoApp(root)
    
    # Simple trick to center the window on the screen
    root.update_idletasks()
    width = root.winfo_width()
    height = root.winfo_height()
    x = (root.winfo_screenwidth() // 2) - (width // 2)
    y = (root.winfo_screenheight() // 2) - (height // 2)
    root.geometry(f'{width}x{height}+{x}+{y}')
    
    root.mainloop()
