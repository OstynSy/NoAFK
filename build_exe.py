import os
import sys
import subprocess
import shutil

def build():
    print("=== Leo Executable Build Automation ===")
    
    # 1. Setup paths
    workspace_dir = os.path.dirname(os.path.abspath(__file__))
    venv_dir = os.path.join(workspace_dir, ".venv")
    
    # Executable paths inside venv (Windows specific)
    pip_path = os.path.join(venv_dir, "Scripts", "pip.exe")
    pyinstaller_path = os.path.join(venv_dir, "Scripts", "pyinstaller.exe")
    
    # 2. Create Virtual Environment if it doesn't exist
    if not os.path.exists(venv_dir):
        print(f"Creating virtual environment in {venv_dir}...")
        try:
            subprocess.run([sys.executable, "-m", "venv", ".venv"], check=True, cwd=workspace_dir)
            print("Virtual environment created successfully.")
        except subprocess.CalledProcessError as e:
            print(f"Failed to create virtual environment: {e}")
            sys.exit(1)
    else:
        print("Virtual environment already exists.")
        
    # 3. Install PyInstaller inside the venv
    print("Installing pyinstaller inside the virtual environment...")
    try:
        # Install pyinstaller using python -m pip to avoid Windows binary replacement issues
        python_path = os.path.join(venv_dir, "Scripts", "python.exe")
        subprocess.run([python_path, "-m", "pip", "install", "pyinstaller"], check=True, cwd=workspace_dir)
        print("PyInstaller installed successfully.")
    except subprocess.CalledProcessError as e:
        print(f"Failed to install dependencies: {e}")
        sys.exit(1)
        
    # 4. Clean up previous build outputs to avoid conflicts
    print("Cleaning previous builds...")
    for folder in ["build", "dist"]:
        path = os.path.join(workspace_dir, folder)
        if os.path.exists(path):
            shutil.rmtree(path)
    
    spec_path = os.path.join(workspace_dir, "Leo.spec")
    if os.path.exists(spec_path):
        os.remove(spec_path)
        
    # 5. Convert icon.png to icon.ico for embedding in exe
    icon_png = os.path.join(workspace_dir, "icon.png")
    icon_ico = os.path.join(workspace_dir, "icon.ico")
    if os.path.exists(icon_png):
        print("Converting icon.png to icon.ico...")
        try:
            python_path = os.path.join(venv_dir, "Scripts", "python.exe")
            subprocess.run([python_path, "-m", "pip", "install", "Pillow"], check=True, cwd=workspace_dir)
            subprocess.run([python_path, "-c",
                "from PIL import Image; img=Image.open('icon.png'); "
                "img.save('icon.ico', format='ICO', sizes=[(256,256),(64,64),(32,32),(16,16)])"],
                check=True, cwd=workspace_dir)
            print("Icon converted successfully.")
        except subprocess.CalledProcessError as e:
            print(f"Warning: Could not convert icon: {e}. Building without embedded icon.")
            icon_ico = None

    # 6. Run PyInstaller
    print("Compiling app.py with PyInstaller...")
    cmd = [
        pyinstaller_path,
        "--onefile",
        "--noconsole",
        "--name", "Leo",
        "--add-data", f"icon.png{os.pathsep}.",
    ]
    if icon_ico and os.path.exists(icon_ico):
        cmd += ["--icon", icon_ico]
    cmd.append("app.py")
    
    try:
        subprocess.run(cmd, check=True, cwd=workspace_dir)
        # Copy icon.png next to the exe so it loads at runtime
        dist_dir = os.path.join(workspace_dir, "dist")
        if os.path.exists(icon_png):
            shutil.copy(icon_png, os.path.join(dist_dir, "icon.png"))
        print("\n==========================================")
        print("BUILD SUCCESSFUL!")
        print(f"Executable created: {os.path.join(dist_dir, 'Leo.exe')}")
        print("==========================================")
    except subprocess.CalledProcessError as e:
        print(f"Failed to compile application with PyInstaller: {e}")
        sys.exit(1)

if __name__ == "__main__":
    build()
