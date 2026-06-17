import tkinter as tk
from tkinter import ttk
import ctypes
import threading
import time
import sys
import math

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
        self.root.geometry("360x480")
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

        # Configure window icon/style
        self.setup_styles()
        self.build_ui()
        self.sun_icon = self._make_sun_image(32)
        self.root.wm_iconphoto(True, self.sun_icon)

        # Handle window closing cleanly
        self.root.protocol("WM_DELETE_WINDOW", self.on_closing)

    def setup_styles(self):
        style = ttk.Style()
        style.theme_use("clam")
        style.configure(".", background=COLOR_BG, foreground=COLOR_TEXT)
        style.configure("TFrame", background=COLOR_BG)
        style.configure("Card.TFrame", background=COLOR_CARD, relief="flat")

    def _draw_sun_face(self, canvas, cx, cy, radius):
        sun_color = "#f9e2af"
        ray_color = "#fab387"
        for i in range(8):
            a = math.pi * 2 * i / 8 - math.pi / 2
            x1 = cx + (radius + 3) * math.cos(a)
            y1 = cy + (radius + 3) * math.sin(a)
            x2 = cx + (radius + 11) * math.cos(a)
            y2 = cy + (radius + 11) * math.sin(a)
            canvas.create_line(x1, y1, x2, y2, fill=ray_color, width=3, capstyle="round")
        canvas.create_oval(cx - radius, cy - radius, cx + radius, cy + radius, fill=sun_color, outline="")
        eye_r = max(1, round(radius * 0.12))
        ex1, ex2, ey = cx - radius * 0.3, cx + radius * 0.3, cy - radius * 0.18
        canvas.create_oval(ex1 - eye_r, ey - eye_r, ex1 + eye_r, ey + eye_r, fill=COLOR_BG, outline="")
        canvas.create_oval(ex2 - eye_r, ey - eye_r, ex2 + eye_r, ey + eye_r, fill=COLOR_BG, outline="")
        canvas.create_arc(cx - radius * 0.45, cy - radius * 0.05,
                          cx + radius * 0.45, cy + radius * 0.5,
                          start=200, extent=-160, outline=COLOR_BG, width=2, style="arc")

    def _make_sun_image(self, size=32):
        img = tk.PhotoImage(width=size, height=size)
        cx = cy = size / 2
        R = size * 0.28
        ray_inner, ray_outer = R + 1, R + size * 0.18
        ray_half = 0.28
        sun_color, ray_color = "#f9e2af", "#fab387"
        rows = []
        for y in range(size):
            row = []
            for x in range(size):
                dx, dy = x - cx, y - cy
                dist = math.sqrt(dx * dx + dy * dy)
                if dist <= R:
                    row.append(sun_color)
                elif ray_inner <= dist <= ray_outer:
                    ang = math.atan2(dy, dx)
                    in_ray = False
                    for i in range(8):
                        ra = math.pi * 2 * i / 8
                        diff = (ang - ra) % (math.pi * 2)
                        diff = min(diff, math.pi * 2 - diff)
                        if diff < ray_half:
                            in_ray = True
                            break
                    row.append(ray_color if in_ray else COLOR_BG)
                else:
                    row.append(COLOR_BG)
            rows.append("{" + " ".join(row) + "}")
        img.put(" ".join(rows))
        return img

    def build_ui(self):
        # Header Section
        header_frame = ttk.Frame(self.root, padding=(20, 15, 20, 5))
        header_frame.pack(fill="x")

        sun_canvas = tk.Canvas(header_frame, width=50, height=50, bg=COLOR_BG, highlightthickness=0)
        sun_canvas.pack()
        self._draw_sun_face(sun_canvas, 25, 25, 16)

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

        # Info Card Section
        card_frame = ttk.Frame(self.root, padding=(20, 10, 20, 20))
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
