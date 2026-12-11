# SolidWorks AI MCP Bridge 项目规则

本文件是本项目的最高开发规则。修改任何代码前先阅读本文件；如与其他说明冲突，以本文件为准。

## 一、项目目标

本项目让 AI 通过 MCP 操作当前运行的 SolidWorks。

整体链路如下：

1. AI 调用 Python MCP 工具。
2. Python 通过 HTTP 把请求发给 C# 插件。
3. C# 插件切回 SolidWorks 主线程执行 SolidWorks API。
4. C# 插件把结果转换成统一格式返回。
5. Python 把结果整理成 AI 能直接理解的内容。

## 二、固定架构

1. `SwAiAddin` 使用 C#、.NET Framework 4.8、x64。
2. `sw_mcp_server` 使用 Python 3.10+ 和 FastMCP。
3. C# 插件是唯一允许调用 SolidWorks API 的地方。
4. Python 只负责 MCP 工具定义、参数校验、HTTP 转发和结果整理。
5. C# 插件使用 `HttpListener` 监听 `http://127.0.0.1:5100/`。
6. Python 使用 `httpx` 调用 C# 插件。
7. FastMCP 固定使用 `stdio` 传输。

## 三、禁止事项

1. 禁止使用 Python `pywin32` 或其他方式直接调用 SolidWorks COM。
2. 禁止在后台线程直接调用 SolidWorks API。
3. 禁止让 MCP 或 HTTP 接口直接使用 SolidWorks 内部单位。
4. 禁止硬编码 `"Front Plane"`、`"前视基准面"` 等本地化名称。
5. 禁止仅凭猜测坐标调用 `SelectByID2` 选择实体面。
6. 禁止把 SolidWorks Interop DLL 的 `EmbedInteropTypes` 设为 `True`。
7. 禁止把项目目标平台改为 `Any CPU` 或 `x86`。
8. 禁止在 Python MCP 进程中使用 `print()`。
9. 禁止把调试日志、警告或异常信息写到 stdout。
10. 禁止绕过统一响应格式直接返回任意文本或任意 JSON。
11. 禁止在未重新扫描拓扑时继续使用旧的 `face_id`。
12. 禁止把临时文件、截图或日志提交到仓库。
13. 禁止在业务代码中新增注释。
14. 禁止使用 React `useEffect`。

## 四、SolidWorks 线程规则

1. 插件加载时必须在 SolidWorks 主线程创建隐藏 `Control`，并立即获取其句柄。
2. 所有 SolidWorks API 调用必须通过该 `Control.Invoke` 执行。
3. HTTP 监听、请求读取、JSON 解析和响应发送可以在后台线程执行。
4. `RouteCommand`、控制器方法和 SolidWorks 对象访问必须在主线程执行。
5. 一次 HTTP 请求对应一次完整的 `Invoke` 调用。
6. 不得在 `Invoke` 内部再次同步等待同一个 UI 调度器，避免死锁。
7. 插件卸载时必须停止监听、取消后台任务、释放调度器并断开 SolidWorks 对象。

## 五、单位规则

1. MCP 工具参数统一使用毫米和度。
2. HTTP 请求参数统一使用毫米和度。
3. HTTP 响应中的长度统一使用毫米。
4. HTTP 响应中的面积统一使用平方毫米。
5. HTTP 响应中的角度统一使用度。
6. C# 调用 SolidWorks API 前必须把毫米转换为米。
7. C# 调用 SolidWorks API 前必须把度转换为弧度。
8. SolidWorks API 返回的长度必须转换为毫米后再对外返回。
9. 浮点数返回前必须按业务精度舍入，默认保留三位小数。
10. 参数名必须带单位后缀，例如 `length_mm`、`radius_mm`、`depth_mm`、`angle_deg`。
11. 内部单位转换必须集中在固定常量或独立方法中，禁止散落魔法数字。

## 六、选择规则

1. 默认基准面必须通过遍历特征树查找 `RefPlane`。
2. 默认基准面使用稳定索引选择，不使用显示名称。
3. 实体面优先通过 `IEntity.Select4` 选择。
4. 拓扑扫描后，为每个面生成当前文档状态下有效的 `face_id`。
5. `face_id` 只在当前拓扑缓存中有效。
6. 任何会改变几何或拓扑的操作完成后，必须使旧面缓存失效。
7. 修改模型后必须重新调用 `inspect_faces`，再使用新的 `face_id`。
8. 选择前必须清除旧选择，避免残留选择影响建模。
9. 无法确认目标对象时必须返回明确错误，不得猜测对象或坐标。

## 七、坐标规则

1. 所有工具必须明确说明坐标属于全局坐标还是局部草图坐标。
2. 新接口优先接收全局三维坐标。
3. 需要局部草图坐标时，C# 必须使用 SolidWorks 数学工具完成转换。
4. 返回坐标时必须注明坐标系和单位。
5. 面中心、法向量、包围盒等数据必须来自 SolidWorks 实际拓扑，不得手工推算代替。

## 八、HTTP 接口规则

1. 固定地址为 `http://127.0.0.1:5100/`。
2. 仅监听本机回环地址，不得改为 `0.0.0.0`。
3. 请求统一使用 `POST` 和 `application/json`。
4. 空请求体统一使用 `{}`。
5. 响应统一使用 UTF-8 JSON。
6. 成功响应格式固定为：

```json
{
  "ok": true,
  "data": {}
}
```

7. 失败响应格式固定为：

```json
{
  "ok": false,
  "error": {
    "code": "ERROR_CODE",
    "message": "用户能看懂的问题",
    "detail": "供排查使用的技术信息"
  }
}
```

8. HTTP 状态码必须与结果一致：
   - 参数错误使用 `400`。
   - 未知接口使用 `404`。
   - 插件内部失败使用 `500`。
   - SolidWorks 忙或超时使用 `503`。
9. 错误码必须稳定，禁止只返回随意的异常文本。
10. 接口新增或变更时必须同步更新接口文档和 Python 工具。
11. 请求和响应必须使用明确 DTO，不得长期依赖 `dynamic`。
12. 一次请求只执行一个可明确描述的操作。

## 九、错误码规则

常用错误码如下：

| 错误码 | 含义 |
| --- | --- |
| `INVALID_ARGUMENT` | 参数缺失、类型错误或数值无效 |
| `NO_ACTIVE_DOCUMENT` | 当前没有打开的 SolidWorks 文档 |
| `UNSUPPORTED_DOCUMENT` | 当前文档类型不支持该操作 |
| `PLANE_NOT_FOUND` | 找不到目标基准面 |
| `FACE_NOT_FOUND` | 目标面不存在 |
| `FACE_ID_EXPIRED` | 面缓存已失效，需要重新扫描 |
| `SELECTION_FAILED` | 目标对象选择失败 |
| `FEATURE_CREATE_FAILED` | 特征创建失败 |
| `CAPTURE_FAILED` | 视图截图失败 |
| `SOLIDWORKS_BUSY` | SolidWorks 正忙或未响应 |
| `UNKNOWN_ENDPOINT` | HTTP 接口不存在 |
| `INTERNAL_ERROR` | 未分类的内部错误 |

## 十、Python MCP 规则

1. FastMCP 必须使用 `stdio` 传输。
2. 禁止使用 `print()`。
3. 调试信息只能输出到 `sys.stderr` 或本地日志文件。
4. Python 工具必须把用户单位参数转换成明确的 HTTP DTO。
5. Python 工具必须检查必填参数、数值范围和允许值。
6. Python 不得保存或猜测 `face_id`，每次都使用工具返回的当前结果。
7. Python 必须检查统一响应中的 `ok`。
8. SolidWorks 错误必须转换成用户能理解的 MCP 错误信息。
9. 图片必须使用 MCP 支持的图片类型返回，不得把大段 Base64 当普通文本返回。
10. HTTP 超时时间必须按操作类型设置，耗时建模操作不得使用过短超时。
11. Python 只做透传和整理，不得重新实现 SolidWorks 建模逻辑。

## 十一、C# 代码规则

1. 项目固定为 .NET Framework 4.8 和 x64。
2. SolidWorks Interop 引用必须设置 `EmbedInteropTypes=False`。
3. 必须引用 `SolidWorks.Interop.sldworks`、`SolidWorks.Interop.swconst` 和 `SolidWorks.Interop.swpublished`。
4. 插件入口、HTTP 服务、请求路由、控制器和 DTO 必须分层。
5. 控制器不得直接处理 HTTP。
6. HTTP 层不得直接调用 SolidWorks API。
7. DTO 字段命名必须稳定，JSON 字段使用蛇形命名。
8. COM 注册 GUID 必须由项目自身生成并固定，禁止使用示例 GUID。
9. 所有可能为空的 SolidWorks 返回值必须检查。
10. 特征创建结果为空时必须返回 `FEATURE_CREATE_FAILED`。
11. 截图临时文件使用后必须删除。
12. 插件卸载必须幂等，重复调用不得导致未处理异常。
13. 禁止吞掉异常后返回成功。
14. 禁止把完整堆栈直接暴露给普通用户。

## 十二、日志规则

1. C# 日志应记录请求路径、请求耗时、错误码和异常摘要。
2. Python 日志必须写到 `sys.stderr` 或本地日志文件。
3. 日志不得包含图片 Base64、完整请求体或其他大块数据。
4. 日志不得记录用户隐私、密钥和无关文件内容。
5. 高频重复日志必须限流，避免拖慢 SolidWorks。
6. 日志用于排查问题，不得影响 MCP 的 stdout 协议数据。

## 十三、测试规则

1. 新增接口至少验证成功、参数错误和 SolidWorks 状态错误。
2. 单位转换必须覆盖毫米到米、度到弧度及反向转换。
3. 线程规则必须验证所有 API 调用都发生在 SolidWorks 主线程。
4. 基准面选择必须在中文和英文 SolidWorks 环境中验证。
5. 面选择必须验证缓存有效、缓存失效和无效 `face_id`。
6. 每个建模接口必须检查特征是否真实创建成功。
7. 修改几何后必须重新扫描拓扑，不能沿用旧结果。
8. 截图必须验证文件可读取、格式正确且临时文件已清理。
9. Python MCP 必须验证 stdout 只有协议数据。
10. 回归测试不得修改用户原有模型而不恢复。
11. 提交前至少执行项目已有的构建、测试和静态检查。

## 十四、验收规则

每个功能完成时必须满足以下条件：

1. 用户能用自然语言触发该功能。
2. 参数使用毫米和度。
3. 操作在 SolidWorks 主线程执行。
4. 成功和失败都有统一格式。
5. 失败时能看懂原因和下一步处理办法。
6. 模型修改后拓扑数据保持有效。
7. 中文和英文 SolidWorks 都能使用。
8. 不依赖 Python 直接调用 SolidWorks COM。
9. MCP stdout 不被日志污染。
10. 相关文档和测试已同步更新。

## 十五、开发流程

1. 写代码前，先用简单语言说明要做什么以及最终用户看到什么。
2. 与用户确认方案后再开始修改。
3. 先实现最小可用功能，再扩展通用能力。
4. 每次改动只解决一个明确问题。
5. 完成后先运行针对性检查，再运行全量检查。
6. 前后端都有改动时，分别运行各自检查。
7. 检查通过后提交并推送到仓库。
8. 若当前目录不是 Git 仓库，必须明确告知用户无法推送，不得伪造推送结果。

## 十六、目录约定

```text
SolidWorks-AI-Bridge/
├── AGENTS.md
├── README.md
├── docs/
│   ├── API.md
│   └── 开发规范.md
├── scripts/
│   ├── build.ps1
│   ├── check.ps1
│   ├── install.ps1
│   ├── install-machine.ps1
│   ├── uninstall.ps1
│   └── uninstall-machine.ps1
├── SwAiAddin/
│   ├── Properties/
│   │   └── AssemblyInfo.cs
│   ├── AddinLog.cs
│   ├── Json.cs
│   ├── Models.cs
│   ├── SwAddin.cs
│   ├── SwController.cs
│   └── SwHttpServer.cs
└── sw_mcp_server/
    ├── tests/
    │   └── test_server.py
    ├── server.py
    └── requirements.txt
```

业务代码放入对应目录，文档放入 `docs`，禁止把无关文件放入项目根目录。

## 十七、分层规则

1. 本文件是项目最高规则，其他项目文档不得与本文件冲突。
2. `docs/治理/00-子宪法.md` 规定规则层级、适用范围、修改方式和例外处理。
3. `docs/治理/01-CSharp插件部门法.md` 约束 C# 插件和 SolidWorks API。
4. `docs/治理/02-Python-MCP部门法.md` 约束 Python MCP 服务。
5. `docs/治理/03-接口契约部门法.md` 约束 HTTP 请求、响应、单位和错误码。
6. `docs/治理/04-测试与发布部门法.md` 约束构建、测试、验收、提交和推送。
7. `docs/开发规范.md` 用于解释整体方案，不承担新增强制规则。
8. 部门法只能细化本文件，不得放宽本文件的禁止事项。
9. 同一事项出现冲突时，按本文件、子宪法、部门法、开发规范的顺序执行。
