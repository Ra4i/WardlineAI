from pathlib import Path

from dotenv import load_dotenv

# Must run before anything imports app.main: Settings are read at import time.
# override=True so a developer's exported shell variables cannot leak into a
# test run.
load_dotenv(Path(__file__).resolve().parent.parent / ".env.test", override=True)
