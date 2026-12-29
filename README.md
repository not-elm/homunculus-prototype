# homunculus-prototype

English | [日本語](README.ja.md)

The goal of this project was to use generative AI to give a desktop pet some autonomy, and to make something that feels closer to its user. But I'm not skilled enough, and I've simply run out of motivation, so I'm making it public and leaving it to anyone who wants to pick it up.

This is still a prototype, and I had Claude Code write most of the code. So I don't think the code itself is much of a reference, but I've written up the architecture and so on in the [docs](https://not-elm.github.io/homunculus-prototype/). Look at those instead.

Note that the docs and the code don't match in places. The docs describe what I was aiming for, and the code hasn't caught up with that.

## Where the idea comes from

For the AI's autonomy I followed a paper called [Generative Agents: Interactive Simulacra of Human Behavior](https://arxiv.org/abs/2304.03442). The elements in that paper, planning, action, reaction, reflection and observation, are the core of the autonomy. I think observation is an especially important one, but it looks hard to pull off for security reasons. More on that in [Problems](#problems) below. For the details of each element, see the [docs](https://not-elm.github.io/homunculus-prototype/).

## Running it

You need Windows, Unity 6000.7.0f1 and a ChatGPT account. A character is included. Open the project in Unity and pick **Homunculus → ビルドして起動 (Windows)** ("build and launch") from the menu. The first time, it also downloads an embedding model of about 150 MB. Once it's up, sign in with ChatGPT and the character's day starts. Be aware that it keeps using your ChatGPT plan's quota for as long as it's running.

## Problems

Not everything is implemented in this prototype, but I've already run into several problems.

### Security

Take observation. I wanted to pick up roughly what the user is doing with Windows API event hooks, and have the AI work out the details from screenshots of the desktop. With a cloud AI that's clearly a security problem, and with a local one you're always short of memory. Observation leads to the AI's reactions, and that's what makes it grow. I consider it essential, so I think this is a problem that has to be solved.

### Limited actions

In the paper, they used a sandbox and managed to form something close to a human society. A desktop pet being what it is, that's hard to reproduce, and so is human-like behavior. Without actions there are no reactions, so it can't grow either.

If you gave it full permission to control the desktop, it could do a bit more, but that comes with security problems of its own.

### Cost

Say you want to put studying into the plan for the day. The way I see it, studying is when learning something raises new questions, you learn about those too, and your knowledge grows from there. A loop like that has to keep running the whole time it's studying, and the token cost piles up. It's not just studying either. The same goes for other actions, and for thinking.

### Where I've ended up

Given these problems, my conclusion for now is that you need a local AI to make this architecture work. But as I said above, that takes a decent PC, and you have to solve the problem of it eating up resources behind whatever the user is doing.

I think that'll be solved once high-quality local AI runs fine on cheap PCs, or even on phones. But by then I have a feeling AI will be built into the OS and a desktop companion will come as standard.

## Contact

If you have questions, ask @not_not_elm on Discord. I'll do my best to answer what I can, but I don't know that much, so don't expect too much. Also, I use a translation tool for English, so I may not get the exact nuance across.

## License

[MIT](LICENSE), except for the character. `Elmer.vrm` comes from [desktop-homunculus](https://github.com/not-elm/desktop-homunculus) and is under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
