import asyncio
import json
import sys
from pathlib import Path

from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client


async def main() -> int:
    root = Path(__file__).resolve().parents[1]
    server_path = root / "sw_mcp_server" / "server.py"
    params = StdioServerParameters(command=sys.executable, args=[str(server_path)])

    async with stdio_client(params) as (read, write):
        async with ClientSession(read, write) as session:
            await session.initialize()
            tools = await session.list_tools()
            names = sorted(tool.name for tool in tools.tools)
            required = {
                "solidworks_health",
                "new_part",
                "create_box",
                "create_plate",
                "create_mounting_plate",
                "cut_circles_on_face",
                "create_rectangular_boss_on_face",
                "cut_rectangular_pocket_on_face",
                "cut_counterbore_holes_on_face",
                "inspect_model",
                "inspect_faces",
                "inspect_edges",
                "fillet_edges",
                "chamfer_edges",
                "extrude_circle_on_face",
                "capture_viewport",
                "undo",
            }
            missing = required.difference(names)
            if missing:
                print(json.dumps({"ok": False, "missing": sorted(missing)}, ensure_ascii=False))
                return 1

            result = await session.call_tool("solidworks_health", {})
            print(json.dumps(
                {
                    "ok": not result.isError,
                    "tools": names,
                    "health": result.structuredContent,
                },
                ensure_ascii=False,
            ))
            return 0 if not result.isError else 1


if __name__ == "__main__":
    raise SystemExit(asyncio.run(main()))
