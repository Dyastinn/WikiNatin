# Help with WikiNatin

## Report a bug

Open an [issue](https://github.com/Dyastinn/WikiNatin/issues) with the steps, what you expected, what happened, and the version from Settings, About. Leave out names, addresses and page text. A security problem goes [another way](SECURITY.md).

## Suggest something

Look at the [ideas](docs/roadmap.md#ideas-for-later) first, then open an issue. Say what you want to do and why, not only how it should look.

## Send a change

For more than a small fix, open an issue first. Then you don't write something that doesn't fit.

1. Set it up as in the [README](README.md#develop). The [developer guide](docs/developer-guide.md) shows where things are, with a first change step by step.
2. Follow the [code rules](docs/design/architecture.md#code-rules). Most have a test that says what is wrong. Write for people: the simple way over the clever one.
3. Add a test. For a bug, one that would have found it.
4. Run `tests/run.sh full`, and try the change in the app itself.
5. Change every document that says otherwise, and send a pull request that says what changed and why.

You may use AI, but you have to understand and explain every line you send.

What you send gets the [MIT license](LICENSE) of the project.
