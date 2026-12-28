# SolidWorks AI MCP Bridge

让 AI 通过 MCP 操作当前运行的 SolidWorks。C# 插件负责所有 SolidWorks API，Python 只负责参数校验和转发。

## 已经能做什么

- 新建零件、装配体、工程图，打开、切换、关闭和列出文档。
- 原地保存或另存文档。
- 新建零件。
- 创建长方体。
- 创建参数化圆角底板。
- 创建四角带安装孔的底板。
- 在指定面上一次切除多个圆孔。
- 读取包围盒、体积、表面积和质量。
- 创建标准外啮合直齿轮。
- 扫描实体面并返回 `face_id`、法向量、面积和全局坐标。
- 扫描实体边并返回 `edge_id`、长度、端点、中点和方向。
- 按边编号创建等半径圆角或指定角度倒角。
- 在指定面上拉伸凸台或切除孔。
- 在指定面上创建矩形凸台或切除矩形凹槽。
- 在指定面上一次创建多个沉头孔。
- 按直线方向或圆周方向阵列已有特征。
- 用 Hole Wizard 创建 ISO/GB/DIN/JIS/ANSI 公制标准安装孔。
- 在实体面或默认基准面上新建草图，画直线、中心线、圆和矩形。
- 用草图拉伸凸台或切除，用直线边作轴旋转凸台或切除。
- 按基准面镜像已有特征，按开口面抽壳。
- 保存零件、新建装配体、插入零件或子装配并添加基础配合。
- 自动或按方向爆炸装配体，并收起爆炸视图。
- 检查装配干涉，返回干涉体积和涉及零件。
- 把选中零件生成子装配，支持轻化和还原。
- 对单个零件完成线性静力学最小闭环：新建静力学研究、指定仿真材料、添加常用约束（固定、滚轮/滑动、对称、铰接），施加可反向的面法向力、全局 XYZ 方向分力或压力，生成网格、求解，并读取应力与位移极值，支持常用应力分量和位移分量。
- 截取当前视图并返回图片。
- 撤销最近操作。

## 运行结构

```text
AI -> Python FastMCP (stdio) -> HTTP 127.0.0.1:5100 -> C# 插件 -> SolidWorks
```

Python 不直接调用 SolidWorks COM。所有 SolidWorks API 都通过 C# 插件切回 SolidWorks 主线程执行。

## 快速开始

1. 安装 Python 依赖：

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r .\sw_mcp_server\requirements.txt
```

2. 构建 C# 插件：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

3. 安装插件，需要确认一次 Windows 管理员权限：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1
```

4. 重启 SolidWorks。

5. 运行完整检查：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\check.ps1
```

## MCP 配置

把下面的路径替换为当前电脑的实际路径：

```json
{
  "mcpServers": {
    "solidworks": {
      "command": "C:\\path\\to\\.venv\\Scripts\\python.exe",
      "args": [
        "C:\\path\\to\\sw_mcp_server\\server.py"
      ]
    }
  }
}
```

## 使用提示

- 所有长度使用毫米，角度使用度。
- 模型发生变化后，旧的 `face_id` 和 `edge_id` 会失效。
- 修改模型后先重新调用 `inspect_faces` 或 `inspect_edges`。
- 打孔圆心使用模型全局坐标，C# 会自动转换到草图坐标。
- 矩形凸台、矩形凹槽和沉头孔的定位点同样使用模型全局坐标。
- 沉头孔是“通孔或盲孔 + 沉台”的几何实现，不是 Hole Wizard 标准特征。
- `create_standard_holes_on_face` 才是 Hole Wizard 标准孔，支持 M3 到 M24 常用规格。
- 阵列使用特征名，特征名来自创建特征接口的返回值。
- 草图坐标使用模型全局坐标，画完先 `close_sketch`，再用返回的草图名拉伸或旋转。
- `create_sketch_on_plane` 的 `plane_index`：0 前视、1 上视、2 右视。
- `extrude_sketch` 的 `through_all` 只建议用于切除；凸台请传明确深度。
- `revolve_sketch` 的旋转轴必须是 `inspect_edges` 返回的直线边。
- `shell_faces` 的 `face_ids` 为空表示封闭抽壳；有开口面时传入对应面编号。
- `mirror_features` 的特征名来自建特征接口的返回值，`plane_index` 与基准面选择一致。
- 线性阵列方向必须是直线边；圆周阵列轴可以是直线边或圆柱面。
- 装配前需要先把零件保存为 `.sldprt`，再用 `new_assembly` 和 `insert_component` 组装。
- `insert_component` 也支持 `.sldasm` 子装配。
- 插入零件时插件会自动把它加载到内存；插入坐标按零件包围盒中心计算。
- 装配配合面编号来自 `inspect_assembly_faces`，装配变化后需要重新扫描。
- 爆炸用 `explode_assembly`，`mode=auto` 自动炸开，`mode=step` 可按方向和距离精确炸开。
- 干涉检查用 `check_interference`，返回干涉数量和体积；检查完会自动关闭面板。
- 生成子装配前必须保存父装配体，`create_subassembly` 会把选中零件替换成子装配。
- `set_assembly_lightweight` 可把整个装配体或指定零件设为轻化，`mode=resolved` 用于还原。
- 轻化时插件会先关闭已打开的零件文档，再切换状态；返回的 `suppression` 为 `1` 表示轻化，`2` 表示还原。
- 重合和同心配合可以单独使用；如果孔轴已经对齐，再叠加配合可能被 SolidWorks 判为过定义。
- `reverse` 用于反转拉伸或切除方向。
- 文档管理接口不会自动保存：`close_document` 默认直接关闭，需要保留修改时传 `save=true`。
- 新文档没有路径时，先调用 `save_document_as`，之后才能用 `save_active_document` 原地保存。
- 打开文档支持只读和轻化模式；已打开的文档会直接切换，不会重复加载。
- `list_documents` 可查看当前所有打开文档和哪个是活动文档。
- 有限元分析使用最新的 `inspect_faces` 面编号，按“新建研究、指定仿真材料、约束、面力或全局方向力或压力、网格、求解、读取结果”的顺序调用。约束可选 `fixed`、`roller`、`symmetric`、`hinge`；面力和压力均可通过 `reverse` 反转法向，全局方向力按 X/Y/Z 分力输入；结果可选 `sx`、`sy`、`sz`、`ux`、`uy`、`uz` 等分量。压力载荷、滚轮/滑动、对称、铰接约束和全局方向力均已完成实机验收；当前只支持单个零件的线性静力学，不能替代正式工程认证。

## 卸载

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\uninstall.ps1
```

## 工程辅助接口

本次补齐了参考几何、材料与质量属性、特征和配置、装配约束和尺寸校验、工程图与制造导出，以及单零件线性静力学最小闭环，合计 92 个 MCP 工具。使用说明和验收边界见 `docs/建模与设计.md`、`docs/装配与检查.md`、`docs/工程图与制造.md`、`docs/有限元分析.md`；实时工程图、完整运动仿真、完整有限元前后处理和其他高级 CAD 能力仍不属于已验证交付范围。

## 文档

- `docs/开发规范.md`
- `docs/治理/00-子宪法.md`
- `docs/API.md`
- `docs/ROADMAP.md`
- `docs/有限元分析.md`
