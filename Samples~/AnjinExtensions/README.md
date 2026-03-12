# Anjin Extensions

Reference implementation of an Agent that playback the Ukai capture data on Anjin.

## Requirements

- Anjin v1.9.0 or later
- Ukai v0.2.0 or later

## 使いかた

1. コンテキストメニューから **Create > Anjin > Ukai Playback Agent** を選択、名前を決めてAgentアセットを作成します
2. 作成したAgentアセットを選択し、Inspectorウィンドウで **Captured Yaml** にUkaiでキャプチャしたYAMLデータを設定します（Assets下に置く必要があります）
3. 必要に応じて **timeoutSeconds** を設定します。これは `GameObject` の出現を待つタイムアウト時間（秒）であり、Agentの寿命ではないので注意してください
4. AnjinのAutopilotSettingsにAgentアセットを設定します
   - Scene単位のキャプチャの場合（推奨）：**Scene Agent Maping** に、対応するSceneとセットで設定します
   - ゲーム起動から通しのキャプチャの場合：**Scene Crossing Agents** に設定します

> [!NOTE]  
> **Captured Yaml** に Assets下のファイルを指定するのは暫定仕様で、本来はバックエンドから取得するようになります。
> 現時点では `AssetDatabase` に依存するため、プレイヤー実行はできません。
