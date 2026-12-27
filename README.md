# SQL Connected Lite

SQL Connected Lite 是一个基于 WPF 的 Windows 桌面数据库客户端，可连接 SQLite、SQL Server 和 MySQL，用于浏览数据库对象、编写并执行 SQL，以及导出查询计划。

[GitHub 仓库](https://github.com/python-12138/SqlConnectedLite) · [MIT 开源协议](LICENSE)

## 功能

- **连接管理**：新建连接时可筛选、搜索并选择数据库类型；测试、保存和删除连接配置；保存的连接可从连接列表中重新载入。
- **选择数据库**：SQL Server 或 MySQL 可先连接服务器，再展开左侧保存连接并选择数据库；SQLite 通过数据库文件路径连接。
- **对象浏览**：查看当前数据库的表，并可选择表生成预览查询。
- **SQL 查询**：编写和执行 SQL，在结果网格中查看查询结果；在 `FROM`、`JOIN`、`UPDATE` 或 `INTO` 后输入时，可根据已加载的表名显示补全建议。
- **执行计划**：导出当前 SQL 的数据库查询计划，便于分析查询性能。导出计划会分析 SQL，不会执行该 SQL。
- **自定义窗口与主题**：无边框窗口、自定义窗口控制按钮和统一资源主题。

## 快速开始

1. 在连接管理器中选择数据库类型，点击“新建”并填写连接信息。
   - **SQLite**：选择或填写数据库文件路径。
   - **SQL Server**：填写服务器和端口，可使用 Windows 身份验证或 SQL 身份验证。
   - **MySQL**：填写主机、端口和用户名；可以先连接服务器，再从数据库列表中选择数据库。
2. 点击“测试连接”检查连接信息，然后点击“保存”保存连接配置。SQL Server 或 MySQL 的初始数据库可以留空。
3. 双击左侧保存的服务器连接建立连接并展开可访问的数据库列表，再单击要查询的数据库。保存配置不包含密码，因此连接时需要重新输入密码；SQL Server Windows 身份验证连接无需输入密码。
4. 在 SQL 编辑器中编写查询，点击“执行 SQL”。连接并选择数据库后，可从对象浏览器查看表；点击“导出执行计划”并选择保存位置以导出当前 SQL 的计划。

> **提示：** SQL Server 的计划以 `.sqlplan`（XML）导出，MySQL 以 `.json` 导出，SQLite 以 `.txt` 导出。数据库服务器可能会根据当前用户的权限限制可见数据库或计划内容。

## 配置与安全

保存的连接配置位于当前 Windows 用户的本地应用数据目录：

```text
%LOCALAPPDATA%\SqlConnectedLite\connections.json
```

配置文件使用 Windows DPAPI 按当前 Windows 用户和设备加密。配置通常不能直接迁移到其他 Windows 用户或设备解密。密码只保存在运行期间的内存中，不写入配置文件。首次读取有效的旧版明文配置时，应用会尝试将其迁移为加密格式；迁移失败会显示错误并保留原文件。

## 构建与运行

### 环境要求

- Windows
- .NET 10 SDK
- Visual Studio 2026（可选，需安装 .NET 桌面开发工作负载）

### 命令行构建

在仓库根目录执行：

```powershell
dotnet build .\SqlConnnectedLite.sln
```

也可以在 Visual Studio 中打开 `SqlConnnectedLite.sln` 并运行 `SqlConnnectedLite.App` 项目。

## 项目结构

```text
src/
  SqlConnnectedLite.App/               WPF 界面、主题和视图模型
  SqlConnnectedLite.Core/              共享模型和数据库服务接口
  SqlConnnectedLite.Providers.Sqlite/  SQLite 数据库服务
  SqlConnnectedLite.Providers.SqlServer/ SQL Server 数据库服务
  SqlConnnectedLite.Providers.MySql/   MySQL 数据库服务
```

各数据库 Provider 依赖 Core 并实现 `IDatabaseService`。新增数据库类型时，可添加对应的 `SqlConnnectedLite.Providers.<Database>` 项目并实现该接口。

## 开源协议

本项目采用 [MIT License](LICENSE)。第三方依赖各自遵循其附带的开源协议。
