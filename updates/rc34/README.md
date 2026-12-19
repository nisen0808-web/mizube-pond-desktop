# 水边的电车 · RC34 源码整合工具

本包提供原始 RC24 至 RC34 的构建和检查流程。它不含可运行的桌面、屏保或已移植的完整 RC24 工程。未改动仓库内 desktop 的 RC18 标识。

## 输入和输出

在 Windows x64 的独立工作目录中保留 rc25 至 rc34、reference 子目录。需要 Python 3.9+、Node.js 18+、.NET Framework 4.x x64 编译器，以及支持同卷硬链接的文件系统。将原始 Mizube_Desktop_3.1_RC24_Source.zip 放在工作目录下，执行以下命令。

```
python rc34\integrate34.py Mizube_Desktop_3.1_RC24_Source.zip
```

工具只接受 SHA-256 为 `A40DFCEC02D3BEB5D96864DDDD2E48BFC2C9B15851CC3107B9B312756970C8AE` 的原始包。它在临时目录里应用累积补丁，核对关键函数、未改条目和产品标识，编译桌面和屏保，核对二者完全一致，运行项目 CPU 与首次加载回归，再次核对二进制文件并检查归档。任何一步失败均不发布最终包，也不覆盖已有文件。

全部通过才生成 Mizube_Desktop_3.1_RC34_Verified.zip，内含生成的源码归档、Mizube.exe、Mizube.scr 和 SHA256SUMS.txt。此工具不会安装应用或切换系统配置。

## 云端测试边界

工作流分别验证 RC24 模拟归档和加入适用补丁的 RC18 参考工程。前者验证脚本和版本变更，后者演练解包、编译、图像回归和打包，并要求将 RC18 识别成 RC34 的尝试失败。参考构建在临时目录内销毁，上传的只有整合工具。不能用这两项测试替代完整原始归档的实测。后台休眠、性能测试和离屏长测的范围见 rc33/README.md。
