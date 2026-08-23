using Xunit;

// 测试涉及 %LOCALAPPDATA% 下的真实文件读写，串行执行避免相互干扰
[assembly: CollectionBehavior(DisableTestParallelization = true)]
