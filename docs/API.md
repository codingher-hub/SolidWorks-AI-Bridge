# HTTP 接口

固定地址：`http://127.0.0.1:5100`

所有请求使用 `POST` 和 JSON。所有长度单位为毫米，角度单位为度。

## 统一响应

成功：

```json
{
  "ok": true,
  "data": {}
}
```

失败：

```json
{
  "ok": false,
  "error": {
    "code": "FACE_ID_EXPIRED",
    "message": "面编号已经失效，请重新扫描模型后再操作。",
    "detail": "The face topology cache was invalidated."
  }
}
```

## `/health`

检查插件连接、当前文档和面缓存状态。

请求：

```json
{}
```

主要返回字段：

- `connected`
- `has_active_document`
- `document_title`
- `document_path`
- `document_type`
- `cached_face_count`
- `face_cache_expired`

## 文档管理

### `/new_document`

按类型新建文档。

请求：

```json
{
  "type": "part",
  "template_path": ""
}
```

要求：

- `type` 支持 `part`、`assembly`、`drawing`。
- `template_path` 为空时使用 SolidWorks 对应类型的默认模板。
- 指定模板时必须是已存在的绝对路径。

返回标题、路径、文档类型、是否为活动文档和修改状态。

### `/open_document`

打开已保存的 `.sldprt`、`.sldasm` 或 `.slddrw`。

请求：

```json
{
  "path": "C:\\work\\parts\\plate.sldprt",
  "configuration": "",
  "read_only": false,
  "lightweight": false,
  "activate": true,
  "silent": true
}
```

要求：

- `path` 必须是已存在的绝对路径。
- 文档已经打开时直接复用，不会重复加载。
- `activate=true` 表示打开后切换到该文档。
- `lightweight=true` 表示以轻化方式打开。
- `read_only=true` 表示以只读方式打开。

返回文档信息、加载错误数和警告数。

### `/activate_document`

切换到已打开的文档。

请求：

```json
{
  "name": "plate.SLDPRT",
  "path": ""
}
```

`name` 和 `path` 至少提供一个；`path` 优先。返回切换错误码和活动文档信息。

### `/close_document`

关闭已打开的文档。

请求：

```json
{
  "name": "",
  "path": "C:\\work\\parts\\plate.sldprt",
  "save": false
}
```

要求：

- `name` 和 `path` 至少提供一个。
- `save=true` 时先原地保存；没有保存路径的文档会返回 `DOCUMENT_NOT_SAVED`。
- `save=false` 时直接关闭，不保存修改。

返回标题、路径、关闭前是否保存和关闭状态。

### `/save_active_document`

原地保存当前文档。

请求：

```json
{}
```

文档没有保存路径时返回 `DOCUMENT_NOT_SAVED`，请改用 `/save_document_as`。

### `/save_document_as`

把当前文档另存到新路径，等同原来的 `/save_document`。

请求：

```json
{
  "path": "C:\\work\\parts\\plate_v2.sldprt"
}
```

`path` 必须是已存在文件夹下的绝对路径。

### `/list_documents`

列出当前打开的所有文档。

请求：

```json
{}
```

返回：

- `document_count`
- `active_title`
- `documents`：每项包含 `title`、`path`、`document_type`、`active`、`modified`

## `/new_part`

使用 SolidWorks 当前默认零件模板新建零件。

请求：

```json
{}
```

## `/create_box`

在上视基准面创建以原点为中心的长方体。

请求：

```json
{
  "length_mm": 100,
  "width_mm": 80,
  "height_mm": 20
}
```

三个尺寸都必须大于 0。

## `/create_spur_gear`

创建标准外啮合直齿轮。齿轮中心位于全局原点，轴线沿草图平面法向。

请求：

```json
{
  "module_mm": 2,
  "teeth": 24,
  "pressure_angle_deg": 20,
  "face_width_mm": 20,
  "bore_diameter_mm": 10
}
```

要求：

- `module_mm` 和 `face_width_mm` 必须大于 0。
- `teeth` 必须是 6 到 300 之间的整数。
- `pressure_angle_deg` 必须在 10 到 35 度之间。
- `bore_diameter_mm` 不能小于 0，并且必须小于齿根圆直径。

主要返回字段包括特征名、齿轮类型、分度圆直径、基圆直径、齿顶圆直径、齿根圆直径、齿廓实体数量和根切风险。

该接口使用渐开线离散轮廓、径向齿根过渡和齿根圆弧，不包含变位、侧隙、修形、公差、材料和强度校核，返回状态固定为 `review_required`。

## `/create_plate`

在上视基准面创建以原点为中心的圆角底板。

请求：

```json
{
  "length_mm": 200,
  "width_mm": 120,
  "thickness_mm": 10,
  "corner_radius_mm": 10
}
```

要求：

- `length_mm`、`width_mm`、`thickness_mm` 必须大于 0。
- `corner_radius_mm` 不能小于 0，并且必须小于底板短边的一半。

返回特征名和实际使用的长、宽、厚、圆角尺寸。

## `/create_mounting_plate`

创建圆角底板，并一次切除四个角上的安装通孔。

请求：

```json
{
  "length_mm": 200,
  "width_mm": 120,
  "thickness_mm": 10,
  "corner_radius_mm": 10,
  "hole_diameter_mm": 6.6,
  "hole_inset_mm": 15,
  "through_all": true
}
```

要求：

- 底板参数与 `/create_plate` 相同。
- `hole_diameter_mm` 和 `hole_inset_mm` 必须大于 0。
- `hole_inset_mm` 必须大于孔半径，并小于底板短边的一半。
- 孔心坐标由插件根据底板尺寸和边距自动计算。

返回底板特征名、孔特征名、孔数量、孔直径、边距和四个孔心坐标。

## `/cut_circles_on_face`

在指定实体面上一次切除多个圆孔。

请求：

```json
{
  "face_id": 9,
  "diameter_mm": 8,
  "holes": [
    { "x_mm": 0, "y_mm": 10, "z_mm": 0 },
    { "x_mm": 50, "y_mm": 10, "z_mm": 0 }
  ],
  "through_all": true,
  "depth_mm": 0,
  "reverse": false
}
```

要求：

- `face_id` 必须来自最近一次 `/inspect_faces`。
- `holes` 必须包含 1 到 50 个孔心对象。
- 孔心使用模型全局坐标，单位为毫米。
- `through_all=false` 时，`depth_mm` 必须大于 0。
- 模型变化后旧 `face_id` 立即失效。

返回孔特征名、使用的面编号、孔数量和孔径。

## `/inspect_model`

读取当前零件的包围盒、体积、表面积和质量。

请求：

```json
{
  "density_kg_m3": 7850
}
```

`density_kg_m3` 必须大于 0。默认值为钢材常用的 `7850 kg/m³`。

主要返回字段：

- `body_count`
- `face_count`
- `total_volume_mm3`
- `surface_area_mm2`
- `mass_kg`
- `bounding_box_min_mm`
- `bounding_box_max_mm`
- `bodies`

## `/inspect_faces`

扫描当前零件的所有实体面。

请求：

```json
{}
```

面数据：

```json
{
  "face_id": 5,
  "body_id": 1,
  "is_planar": true,
  "area_mm2": 8000,
  "normal": [0, 1, 0],
  "center_mm": [0, 20, 0],
  "box_min_mm": [-50, 20, -40],
  "box_max_mm": [50, 20, 40],
  "center_source": "bounding_box"
}
```

`center_mm` 当前是面包围盒中心，属于模型全局坐标。

## `/inspect_edges`

扫描当前零件的所有实体边。

请求：

```json
{}
```

边数据：

```json
{
  "edge_id": 1,
  "body_id": 1,
  "curve_type": "line",
  "is_line": true,
  "is_closed": false,
  "length_mm": 20,
  "start_mm": [-50, 20, 40],
  "end_mm": [-50, 0, 40],
  "midpoint_mm": [-50, 10, 40],
  "direction": [0, -1, 0],
  "adjacent_face_count": 2,
  "center_source": "curve_evaluation"
}
```

说明：

- `edge_id` 只对当前模型状态有效。
- `direction` 当前仅对直线边返回单位方向向量。
- 模型变化后旧边编号立即失效。

## `/fillet_edges`

按边编号为一条或多条实体边创建等半径圆角。

请求：

```json
{
  "edge_ids": [1, 2, 3, 4],
  "radius_mm": 5
}
```

要求：

- `edge_ids` 必须来自最近一次 `/inspect_edges`。
- `edge_ids` 数量必须在 1 到 50 之间，不能重复。
- `radius_mm` 必须大于 0。

返回圆角特征名、边数量、边编号和圆角半径。

## `/chamfer_edges`

按边编号为一条或多条实体边创建倒角。

请求：

```json
{
  "edge_ids": [1, 2, 3, 4],
  "distance_mm": 2,
  "angle_deg": 45
}
```

要求：

- `edge_ids` 必须来自最近一次 `/inspect_edges`。
- `edge_ids` 数量必须在 1 到 50 之间，不能重复。
- `distance_mm` 必须大于 0。
- `angle_deg` 必须大于 0 并小于 90 度。

返回倒角特征名、边数量、边编号、倒角距离和角度。

## `/extrude_circle_on_face`

在指定面画圆并拉伸凸台或切除孔。圆心使用模型全局坐标。

请求：

```json
{
  "face_id": 5,
  "center_x_mm": 0,
  "center_y_mm": 20,
  "center_z_mm": 0,
  "radius_mm": 15,
  "depth_mm": 20,
  "is_cut": true,
  "reverse": false
}
```

要求：

- `face_id` 必须来自最近一次 `/inspect_faces`。
- `radius_mm` 和 `depth_mm` 必须大于 0。
- `is_cut=true` 表示切除，`false` 表示凸台。
- `reverse=true` 表示反转拉伸方向。
- 模型变化后旧面编号立即失效。

## `/extrude_rectangle_on_face`

在指定面上画矩形并拉伸凸台或切除凹槽。矩形中心使用模型全局坐标。

请求：

```json
{
  "face_id": 5,
  "center_x_mm": 0,
  "center_y_mm": 20,
  "center_z_mm": 0,
  "length_mm": 40,
  "width_mm": 30,
  "depth_mm": 8,
  "is_cut": false,
  "reverse": false
}
```

要求：

- `face_id` 必须来自最近一次 `/inspect_faces`。
- `length_mm`、`width_mm`、`depth_mm` 必须大于 0。
- `is_cut=false` 表示矩形凸台，`true` 表示矩形凹槽。
- `reverse=true` 表示反转拉伸方向。
- 模型变化后旧面编号立即失效。

返回特征名、使用的面编号、中心坐标、长、宽、深和类型（`boss` 或 `pocket`）。

## `/cut_counterbore_holes_on_face`

在指定实体面上一次切除多个沉头孔。实现方式是“通孔或盲孔 + 沉台”两步切除，不是 Hole Wizard 标准特征。

请求：

```json
{
  "face_id": 5,
  "hole_diameter_mm": 6.6,
  "counterbore_diameter_mm": 11,
  "counterbore_depth_mm": 5,
  "holes": [
    { "x_mm": -50, "y_mm": 20, "z_mm": -30 },
    { "x_mm": 50, "y_mm": 20, "z_mm": -30 }
  ],
  "through_all": true,
  "hole_depth_mm": 0
}
```

要求：

- `face_id` 必须来自最近一次 `/inspect_faces`。
- `hole_diameter_mm`、`counterbore_diameter_mm`、`counterbore_depth_mm` 必须大于 0。
- `counterbore_diameter_mm` 必须大于 `hole_diameter_mm`。
- `holes` 必须包含 1 到 50 个孔心对象。
- 孔心使用模型全局坐标，单位为毫米。
- `through_all=false` 时，`hole_depth_mm` 必须大于 0。
- 模型变化后旧面编号立即失效。

返回通孔特征名、沉台特征名、孔数量、孔径、沉台直径、沉台深度和是否通孔。

## `/linear_pattern`

按直线方向阵列已有特征。

请求：

```json
{
  "feature_names": ["切除-拉伸1"],
  "direction_edge_id": 7,
  "count": 5,
  "spacing_mm": 15,
  "direction_edge2_id": 0,
  "count2": 1,
  "spacing2_mm": 0,
  "reverse1": false,
  "reverse2": false
}
```

要求：

- `feature_names` 必须包含 1 到 20 个当前模型中的特征名，不能为空或重复。
- 特征名来自建特征接口的返回值。
- `direction_edge_id` 必须来自最近一次 `/inspect_edges`，并且是直线边。
- `count` 必须是 2 到 1000 之间的整数。
- `spacing_mm` 必须大于 0。
- 使用第二方向时，`count2` 必须大于 1，`direction_edge2_id` 必须来自最近一次 `/inspect_edges`，`spacing2_mm` 必须大于 0。
- `reverse1`、`reverse2` 用于反转对应方向。
- 模型变化后旧边编号立即失效。

返回阵列特征名、被阵列特征、方向边编号、数量、间距和方向反转状态。

## `/circular_pattern`

绕直线边或圆柱面阵列已有特征。

请求：

```json
{
  "feature_names": ["切除-拉伸2"],
  "count": 6,
  "spacing_deg": 60,
  "axis_edge_id": 0,
  "axis_face_id": 7,
  "reverse": false,
  "equal_spacing": true
}
```

要求：

- `feature_names` 规则与 `/linear_pattern` 相同。
- `axis_edge_id` 和 `axis_face_id` 必须且只能提供一个。
- `axis_edge_id` 必须来自最近一次 `/inspect_edges`，并且是直线边。
- `axis_face_id` 必须来自最近一次 `/inspect_faces`，通常是圆柱面。
- `count` 必须是 2 到 1000 之间的整数。
- `spacing_deg` 是相邻实例的夹角，必须大于 0 并小于 360 度。
- `reverse` 用于反转旋转方向。
- `equal_spacing=true` 表示等间距阵列。
- 模型变化后旧边编号和面编号立即失效。

返回阵列特征名、被阵列特征、旋转轴编号、数量、夹角和等间距状态。

## `/create_standard_holes_on_face`

使用 SolidWorks Hole Wizard 在指定实体面上创建标准安装孔。

请求：

```json
{
  "face_id": 5,
  "holes": [
    { "x_mm": -80, "y_mm": 10, "z_mm": -40 },
    { "x_mm": 80, "y_mm": 10, "z_mm": -40 }
  ],
  "standard": "iso",
  "fastener": "socket_head_cap_screw",
  "size": "M6",
  "hole_type": "counterbore",
  "through_all": true,
  "depth_mm": 0,
  "hole_diameter_mm": 0,
  "counterbore_diameter_mm": 0,
  "counterbore_depth_mm": 0,
  "head_clearance_mm": 0
}
```

要求：

- `face_id` 必须来自最近一次 `/inspect_faces`。
- `holes` 必须包含 1 到 50 个孔心对象，使用模型全局坐标。
- `standard` 支持 `iso`、`ansi_metric`、`gb`、`din`、`jis`。
- `fastener` 支持 `socket_head_cap_screw`、`hex_cap_screw`、`flat_head_82`、`pan_head`。
- `hole_type` 支持 `counterbore`、`countersink`、`simple`。
- `size` 使用公制规格，例如 `M3`、`M4`、`M5`、`M6`、`M8`。
- `through_all=false` 时，`depth_mm` 必须大于 0。
- 孔径和沉台尺寸填 0 表示使用内置标准默认值。
- 模型变化后旧面编号立即失效。

返回 Hole Wizard 特征名、孔数量、标准、螺钉类型、规格、实际孔径、沉台直径和沉台深度。

## 草图包

草图包用于先画轮廓，再用特征包生成凸台、切除、旋转或抽壳。坐标统一使用模型全局坐标，单位为毫米；插件会自动换算到当前草图坐标系。

### `/create_sketch_on_face`

在指定实体面上新建草图。

请求：

```json
{
  "face_id": 9
}
```

要求：

- `face_id` 必须来自最近一次 `/inspect_faces`。
- 当前不能已有活动草图；需要先调用 `/close_sketch`。

返回 `sketch_base`、`face_id` 和 `active`。

### `/create_sketch_on_plane`

在默认基准面上新建草图。基准面通过特征树中的 `RefPlane` 索引选择，不依赖中英文名称。

请求：

```json
{
  "plane_index": 1
}
```

`plane_index`：`0` 前视、`1` 上视、`2` 右视。

返回 `sketch_base`、`plane_index` 和 `active`。

### `/sketch_line`

在当前草图中画直线。

请求：

```json
{
  "start_x_mm": 0,
  "start_y_mm": 0,
  "start_z_mm": 0,
  "end_x_mm": 40,
  "end_y_mm": 0,
  "end_z_mm": 0
}
```

四个端点坐标都必须是有限数值。返回 `entity_type`、`length_mm`、`start_mm` 和 `end_mm`。

### `/sketch_centerline`

在当前草图中画中心线，参数和返回字段与 `/sketch_line` 相同，`entity_type` 为 `centerline`。

### `/sketch_circle`

在当前草图中画圆。

请求：

```json
{
  "center_x_mm": 0,
  "center_y_mm": 0,
  "center_z_mm": 0,
  "radius_mm": 8
}
```

`radius_mm` 必须大于 0。返回 `entity_type`、`radius_mm`、`diameter_mm` 和 `center_mm`。

### `/sketch_rectangle`

在当前草图中画以中心定位的矩形。

请求：

```json
{
  "center_x_mm": 0,
  "center_y_mm": 0,
  "center_z_mm": 0,
  "length_mm": 80,
  "width_mm": 50
}
```

`length_mm` 和 `width_mm` 必须大于 0。返回 `entity_type`、`length_mm`、`width_mm` 和 `center_mm`。

### `/close_sketch`

结束当前草图，返回草图特征名。

请求：

```json
{}
```

返回 `sketch_name` 和 `feature_name`，后续拉伸或旋转使用该特征名。没有活动草图时返回 `NO_ACTIVE_SKETCH`。

## 特征包

特征包基于已结束的草图或已有特征生成实体特征。所有长度使用毫米，角度使用度。

### `/extrude_sketch`

用已有草图做拉伸凸台或切除。

请求：

```json
{
  "sketch_name": "草图1",
  "depth_mm": 20,
  "is_cut": false,
  "through_all": false,
  "reverse": false,
  "draft_angle_deg": 0,
  "merge": true
}
```

要求：

- `sketch_name` 必须来自 `/close_sketch` 的返回值。
- `through_all=false` 时，`depth_mm` 必须大于 0。
- `draft_angle_deg` 必须大于等于 0 并小于 89 度。
- `is_cut=true` 表示切除，`false` 表示凸台。
- `through_all=true` 只建议用于切除；凸台请传明确深度。
- `reverse=true` 表示反转拉伸方向。
- `merge=true` 表示与已有实体合并。

返回 `feature_name`、`sketch_name`、`type`、`through_all`、`depth_mm`、`draft_angle_deg` 和 `reverse`。

### `/revolve_sketch`

用已有草图和直线边作为旋转轴创建旋转特征。

请求：

```json
{
  "sketch_name": "草图2",
  "axis_edge_id": 7,
  "angle_deg": 360,
  "is_cut": false,
  "reverse": false,
  "merge": true
}
```

要求：

- `sketch_name` 必须来自 `/close_sketch` 的返回值。
- `axis_edge_id` 必须来自最近一次 `/inspect_edges`，并且是直线边。
- `angle_deg` 必须大于 0 且不超过 360 度。
- `is_cut=true` 表示旋转切除，`false` 表示旋转凸台。

返回 `feature_name`、`sketch_name`、`axis_edge_id`、`angle_deg`、`type` 和 `reverse`。

### `/mirror_features`

把已有特征镜像到默认基准面。

请求：

```json
{
  "feature_names": ["切除-拉伸1"],
  "plane_index": 2,
  "merge": true,
  "geometry_pattern": false
}
```

要求：

- `feature_names` 必须包含 1 到 20 个当前模型中的特征名，不能重复。
- 特征名来自建特征接口的返回值。
- `plane_index`：`0` 前视、`1` 上视、`2` 右视。
- `geometry_pattern=true` 表示镜像几何体阵列，通常保持 `false`。

返回 `feature_name`、`feature_names`、`plane_index`、`merge` 和 `geometry_pattern`。

### `/shell_faces`

按指定开口面创建抽壳。

请求：

```json
{
  "face_ids": [9],
  "thickness_mm": 2,
  "outward": false
}
```

要求：

- `face_ids` 必须来自最近一次 `/inspect_faces`，可以是 0 到 50 个面编号。
- `face_ids` 为空表示封闭抽壳。
- `thickness_mm` 必须大于 0。
- `outward=true` 表示向外加厚。
- 模型变化后旧面编号立即失效。

返回 `feature_name`、`face_ids`、`thickness_mm` 和 `outward`。

## `/save_document`

把当前零件或装配体保存到指定绝对路径。

请求：

```json
{
  "path": "C:\\work\\parts\\plate.sldprt"
}
```

`path` 必须是已存在文件夹下的绝对路径。返回实际路径、文档标题和保存错误/警告数。

## `/new_assembly`

使用 SolidWorks 默认装配体模板新建装配体。

请求：

```json
{}
```

返回装配体标题和类型。

## `/insert_component`

向当前装配体插入已保存的零件或子装配。

请求：

```json
{
  "path": "C:\\work\\parts\\plate.sldprt",
  "configuration": "",
  "x_mm": 0,
  "y_mm": 0,
  "z_mm": 0
}
```

要求：

- 当前文档必须是装配体。
- `path` 必须是已存在的 `.sldprt` 或 `.sldasm` 绝对路径。
- 位置单位为毫米。
- 插件会自动把文件静默加载到 SolidWorks 内存，再插入装配体。
- `x_mm`、`y_mm`、`z_mm` 按 SolidWorks `AddComponent5` 规则相对零件包围盒中心定位。

返回组件名、路径、文档类型（`part` 或 `subassembly`）、配置和插入位置。

## `/inspect_assembly`

列出当前装配体的组件。

请求：

```json
{}
```

返回组件名、文件路径、位置、压缩状态和实体数量。

## `/inspect_assembly_faces`

扫描当前装配体所有组件的实体面，为配合生成面编号。

请求：

```json
{}
```

面数据包含：

- `face_id`
- `component_name`
- `is_planar`
- `is_cylinder`
- `area_mm2`
- `center_mm`
- `normal`

说明：

- `center_mm` 和 `normal` 已转换到装配体全局坐标。
- 装配体变化后旧面编号立即失效。

## `/add_assembly_mate`

在两个装配面之间添加配合。

请求：

```json
{
  "face_id1": 12,
  "face_id2": 6,
  "mate_type": "coincident",
  "align": "closest",
  "flip": false,
  "distance_mm": 0,
  "angle_deg": 0
}
```

要求：

- 两个面编号必须来自最近一次 `/inspect_assembly_faces`，且不能相同。
- `mate_type` 支持 `coincident`、`concentric`、`perpendicular`、`parallel`、`distance`、`angle`。
- `align` 支持 `closest`、`aligned`、`anti_aligned`。
- `distance` 配合要求 `distance_mm` 大于 0。
- `angle` 配合要求 `angle_deg` 大于 0。

返回配合特征名、配合类型、两个组件名和 SolidWorks 配合状态码。

## `/explode_assembly`

创建或更新装配爆炸视图。

自动爆炸：

```json
{
  "mode": "auto"
}
```

指定方向爆炸：

```json
{
  "mode": "step",
  "component_names": ["板-1", "板-2"],
  "distance_mm": 30,
  "direction": "z",
  "reverse": false,
  "rotation_deg": 0,
  "rotate_about_origin": false,
  "auto_space": false
}
```

要求：

- `mode` 支持 `auto` 和 `step`。
- `step` 模式必须提供 `component_names`，名称来自 `/inspect_assembly`。
- `distance_mm` 必须大于 0。
- `direction` 支持 `x`、`y`、`z`。
- `rotation_deg` 必须在 0 到 360 度之间。
- `auto_space=true` 时 SolidWorks 会自动等距摆放，旋转参数会被忽略。

返回模式、是否爆炸、爆炸视图名、视图数量、爆炸步骤数量和参与零部件。

## `/collapse_exploded`

收起当前装配体的爆炸视图。

请求：

```json
{}
```

返回 `collapsed`。

## `/check_interference`

检查当前装配体的干涉。

请求：

```json
{
  "treat_coincidence_as_interference": false,
  "include_multibody": true,
  "ignore_hidden_bodies": true
}
```

返回：

- `interference_count`
- `has_interference`
- `interferences`：每项包含 `volume_mm3`、`possible_interference` 和 `component_names`

说明：

- 检查完成后会自动关闭干涉检查面板，避免占用 SolidWorks 界面。
- 重合面默认不算干涉，可通过 `treat_coincidence_as_interference=true` 打开。

## `/create_subassembly`

把选中的零部件生成子装配，并在父装配体中替换为子装配。

请求：

```json
{
  "path": "C:\\work\\assemblies\\drawer_unit.sldasm",
  "component_names": ["侧板-1", "底板-1", "隔板-1"]
}
```

要求：

- 父装配体必须已经保存。
- `path` 必须是新的 `.sldasm` 绝对路径，目标文件夹必须存在。
- `component_names` 必须包含 1 到 50 个当前装配体中的零部件名，不能重复。
- 插件会临时打开“保存新零部件到外部文件”选项，生成后恢复原设置。

返回子装配路径、是否创建成功、文件是否存在、参与零部件和新的子装配组件名。

## `/set_assembly_lightweight`

把装配体零部件设为轻化或还原。

请求：

```json
{
  "component_names": [],
  "mode": "lightweight"
}
```

要求：

- `mode` 支持 `lightweight` 和 `resolved`。
- `component_names` 为空表示整个装配体。
- 指定名称时最多 50 个，不能重复。
- 子装配会按 SolidWorks 规则处理其内部零件。

返回模式、是否执行成功、组件数量和每个组件的抑制状态。

## `/capture_viewport`

截取当前模型视图。

请求：

```json
{
  "view": "isometric"
}
```

`view` 可选：

- `isometric`
- `front`
- `top`
- `right`

返回 `image_base64`、`view`、`width` 和 `height`。

## `/undo`

撤销最近操作并清空面缓存。

请求：

```json
{
  "steps": 1
}
```

`steps` 必须在 1 到 20 之间。

## 错误码

- `INVALID_ARGUMENT`
- `NO_ACTIVE_DOCUMENT`
- `DOCUMENT_NOT_FOUND`
- `DOCUMENT_NOT_SAVED`
- `UNSUPPORTED_DOCUMENT`
- `PLANE_NOT_FOUND`
- `FACE_NOT_FOUND`
- `FACE_ID_EXPIRED`
- `EDGE_NOT_FOUND`
- `EDGE_ID_EXPIRED`
- `FEATURE_NOT_FOUND`
- `SELECTION_FAILED`
- `FEATURE_CREATE_FAILED`
- `NO_ACTIVE_SKETCH`
- `ASSEMBLY_NOT_SAVED`
- `CAPTURE_FAILED`
- `SOLIDWORKS_BUSY`
- `UNKNOWN_ENDPOINT`
- `INTERNAL_ERROR`
- `SIMULATION_UNAVAILABLE`
- `SIMULATION_STUDY_EXISTS`
- `SIMULATION_STUDY_NOT_FOUND`
- `SIMULATION_SETUP_FAILED`
- `SIMULATION_MESH_FAILED`
- `SIMULATION_SOLVE_FAILED`
- `SIMULATION_RESULTS_UNAVAILABLE`

## 工程图与制造扩展

以下 8 个 POST 接口已接入 MCP；单位规则相同，请求/响应为统一 JSON；具体参数和返回字段分别见 [工程图与制造](工程图与制造.md)。视图创建在实机验收时返回 `FEATURE_CREATE_FAILED`，不能视为可用出图流程。

- `/create_drawing_views`
- `/inspect_drawing`
- `/insert_drawing_dimensions`
- `/insert_drawing_annotation`
- `/add_bom`
- `/add_bom_balloons`
- `/export_manufacturing`
- `/export_drawing_dxf`

## 建模工程辅助

以下 20 个 POST 接口已接入 MCP，参数单位和已知限制见 [建模与设计](建模与设计.md)。创建和修改接口会按操作失效拓扑缓存，失败不得视为改动成功。

- `/inspect_coordinate_systems`
- `/create_reference_plane`
- `/create_reference_axis`
- `/create_reference_point`
- `/create_coordinate_system`
- `/transform_coordinates`
- `/inspect_material`
- `/set_material`
- `/inspect_geometry_properties`
- `/inspect_feature`
- `/rename_feature`
- `/delete_feature`
- `/set_feature_state`
- `/inspect_assembly_mates`
- `/edit_assembly_mate`
- `/rename_dimension`
- `/inspect_configurations`
- `/create_configuration`
- `/set_active_configuration`
- `/delete_configuration`

## 装配与检查

以下 5 个 POST 接口已接入 MCP；参数、采样规则和只读限制见 [装配与检查](装配与检查.md)。规则提示不等同于强度校核或制造认证。

- `/inspect_assembly_constraints`
- `/inspect_dimensions`
- `/set_dimension`
- `/set_component_pose`
- `/check_model_rules`

## 有限元分析

以下 9 个 POST 接口已接入 MCP，只覆盖单个零件的线性静力学最小闭环；约束支持 `fixed`、`roller`、`symmetric`、`hinge`，面法向力与压力载荷支持 `reverse` 反转，全局方向力支持按 X/Y/Z 分力输入，结果读取支持选择常见应力与位移分量。请求参数、返回字段、实机验收和限制见 [有限元分析](有限元分析.md)。所有长度使用毫米，力使用牛顿，压力使用 MPa，结果应力使用 MPa，结果位移使用毫米。

- `/create_simulation_study`
- `/assign_simulation_material`
- `/add_simulation_restraint`
- `/add_simulation_force`
- `/add_simulation_global_force`
- `/add_simulation_pressure`
- `/create_simulation_mesh`
- `/run_simulation_study`
- `/get_simulation_results`

所有请求体应按 UTF-8 发送；JSON 字符串也可使用 Unicode 转义。
