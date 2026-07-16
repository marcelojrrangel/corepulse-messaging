```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.8875)
Unknown processor
.NET SDK 10.0.302
  [Host] : .NET 10.0.10 (10.0.1026.32716), X64 RyuJIT AVX2

Runtime=.NET 9.0  IterationCount=5  WarmupCount=2  

```
| Method          | Mean | Error |
|---------------- |-----:|------:|
| PublishInMemory |   NA |    NA |

Benchmarks with issues:
  TransportBenchmarks.PublishInMemory: Job-IPCSRM(Runtime=.NET 9.0, IterationCount=5, WarmupCount=2)
