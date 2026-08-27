# Puzzline 效果与触发时机

运行时原版注册 186 个 `OriginalEffects`：179 个普通卡牌效果和 7 个教程
内部效果；此外还有 5 个 `GlobalEffects`。编辑器开放 179 个普通原版效果
和 Mod 提供的 `CodexDraw2Self`，共 180 项。

## 15 个触发时机

| 标识 | 含义 |
|---|---|
| `StartOfGame` | 游戏开始 |
| `StartOfTurn` | 回合开始 |
| `OnPlay` | 打出卡牌时 |
| `AfterPlayCard` | 完成打牌流程后 |
| `OnDraw` | 抽到卡牌时 |
| `OnDiscard` | 卡牌被弃置时 |
| `OnPassTurn` | 玩家跳过或放弃回合时 |
| `EndOfTurn` | 回合结束 |
| `Cleanup` | 回合清理阶段 |
| `GoNextPlayer` | 准备切换到下一位玩家时 |
| `CheckWinCondition` | 检查胜利条件时 |
| `OnGoing` | 持续状态刷新时 |
| `OnBoard` | 卡牌位于出牌区时，由 `OnGoing` 阶段检查 |
| `OnPassed` | 卡牌被传递给其他玩家时 |
| `SetOnPlayTriggerCount` | 设置出牌效果触发次数时 |

普通卡牌效果实际使用其中 11 种；`Cleanup`、`GoNextPlayer`、
`CheckWinCondition` 和 `SetOnPlayTriggerCount` 主要由全局流程效果使用。

## 四类操作槽

- `TriggeredEffect`：显式触发并依次结算。
- `EventEffect`：在流程事件中提供处理或拦截逻辑。
- `IndependentEffect`：持续状态或无需进入普通触发队列的逻辑。
- `ReplacementEffect`：引擎预留槽；当前版本没有原版效果使用它。

每个原版效果会保留自己的操作类型、触发时机和优先级。同一优先级下，
编辑器中的效果顺序会影响它们加入结算列表的顺序。
