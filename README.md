![Free Manager 1.9.1, por Baziels](docs/capa.png)

# Free Manager 1.9.1 • Versão de teste

> **Testado apenas no patch GOGOSZ Ultimate 2027.** Use um novo slot na primeira troca.

Troque de clube durante a temporada na Master Liga do PES 2021, sem esperar uma proposta ou simular partidas. Você assume o novo time na mesma data, preservando a campanha e os resultados já registrados no save. O editor ajusta o clube controlado, a liga e a agenda de partidas já definidas.

Por exemplo, se você está em abril no Confiança e escolhe o Grêmio, assume o Grêmio em abril, com a classificação que ele já alcançou nessa carreira. Os resultados anteriores do Confiança continuam no histórico da competição.

**[Baixar Free Manager 1.9.1 para Windows x64](https://github.com/Baziels/FreeManager/releases/download/v1.9.1/FreeManager-1.9.1-Windows-x64.zip)** · [Notas de teste](https://github.com/Baziels/FreeManager/releases/tag/v1.9.1)

**Windows x64 • GOGOSZ Ultimate 2027 • Português do Brasil • Versão 1.9.1**

## Correções da versão 1.9.1

- Clubes sem calendário agora aparecem na lista com a indicação **Sem jogos**. Quando há partidas, mas a liga não pode ser confirmada, o editor mostra **Liga incerta**.
- Para evitar travamentos após a troca, o editor verifica a liga e a agenda antes de gravar. O clube precisa ter pelo menos nove rodadas consecutivas desde o início da liga, sem repetições. Se a validação falhar, a troca é bloqueada.
- Se o campo de liga do clube de origem estiver divergente, o editor aceita a liga confirmada pelas partidas do calendário.

## Download e primeira troca

1. Em **Releases**, baixe `FreeManager-1.9.1-Windows-x64.zip`. Os arquivos “Source code” são destinados a desenvolvedores.
2. Extraia a pasta inteira, mantendo a pasta `motor` ao lado de `FreeManager.exe`.
3. Salve a carreira e feche o PES. Abra o editor, selecione o slot e clique em **Ler carreira**.
4. Confira o clube e a data. Pesquise o destino pelo nome ou ID, ou filtre a lista por liga.
5. Na primeira troca, use **Novo slot**. Escolha um espaço livre, confirme e carregue esse slot no PES.

![Exemplo da interface com a troca do Confiança para o Grêmio em um novo slot](docs/interface.png)

## Escolha o que fazer com o save

| Ação | Resultado |
| --- | --- |
| Novo slot | Mantém a carreira original e grava a troca em um espaço livre de 1 a 20. |
| Substituir original | Grava sobre o slot escolhido após confirmação. Não mantém backup. |
| Excluir slot | Apaga o arquivo ML e os complementos GOGOSZ reconhecidos após confirmação. Não usa a Lixeira. |

**Substituir e excluir são ações permanentes.** Prefira slots de 1 a 10 quando possível. Confira calendário, tabela, elenco e orçamento no PES antes de continuar a carreira.

## Compatibilidade e limites

- Windows de 64 bits com .NET Framework 4.8. O editor funciona fora do jogo e não requer o Sider.
- Testado com saves do **PES 2021 com GOGOSZ Ultimate 2027**. A leitura exige os complementos do patch. Esta versão não oferece suporte ao PES sem patch, ao Football Life ou a outros patches.
- Um clube pode aparecer na busca sem estar disponível para troca. Teste o novo slot no PES antes de continuar a temporada.
- O programa preserva os registros de contratos, treinos e orçamento. Não transfere saldos manualmente nem altera a memória do jogo.

Consulte o [guia de uso e solução de problemas](LEIA-ME.txt). Para relatar falhas, informe a versão do patch, os clubes, a data da carreira e a mensagem exibida. Oculte nomes de usuário e identificadores. Não publique saves pessoais.

## Compilar no Windows

Clone ou extraia o repositório e execute `.\build.ps1` no PowerShell a partir da raiz. O script usa o compilador C# do .NET Framework de 64 bits, verifica o SHA-256 do motor incluído e gera o programa em `dist/FreeManager-1.9.1-Windows-x64/`. Não é preciso baixar dependências durante a compilação.

## Créditos e licença

Free Manager por **Baziels**, sob a [licença MIT](LICENSE). O motor [pes21-ml](https://github.com/felipemikeias/pes21-ml-editor) de Felipe Mikeias é distribuído separadamente na pasta motor, com [MIT](motor/LICENSE-MIT), [Apache-2.0](motor/LICENSE-APACHE) e [avisos de terceiros](motor/THIRD_PARTY_NOTICES.md).

Projeto independente, sem vínculo oficial com a KONAMI ou a equipe GOGOSZ. O jogo e o patch não estão incluídos.
