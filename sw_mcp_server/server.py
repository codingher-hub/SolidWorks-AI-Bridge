from app import mcp
from bridge import SolidWorksError, _call_sw, call_sw
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name
from tools.documents import *
from tools.parts import *
from tools.holes import *
from tools.patterns import *
from tools.assembly import *
from tools.assembly_advanced import *
from tools.sketch import *
from tools.features import *
from tools.view import *
from tools.diagnostics import *
from tools.drawings import *
from tools.engineering import *
from tools.simulation import *


def main() -> None:
    mcp.run(transport="stdio")


if __name__ == "__main__":
    main()
