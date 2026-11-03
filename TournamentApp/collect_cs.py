# -*- coding: utf-8 -*-
r"""
Собирает код из всех файлов *.cs во всех подпапках в один текстовый файл.

Каждый фрагмент кода предваряется заголовком с именем файла и относительным
путём до него, чтобы потом можно было понять, откуда взят код.

Использование:
    python collect_cs.py                     # корень = текущая директория, вывод = all_cs_code.txt
    python collect_cs.py C:\Projects\TMS     # указать корень поиска
    python collect_cs.py C:\Projects\TMS result.txt   # указать корень и имя выходного файла
"""

import os
import sys


def collect_cs(root_dir=".", output_file="all_cs_code.txt"):
    """Обходит root_dir рекурсивно, копирует содержимое всех .cs файлов
    в output_file, каждый блок предваряется заголовком с названием файла
    и относительным путём до него."""

    # Нормализуем корневой путь, чтобы корректно вычислять относительные пути
    root_dir = os.path.abspath(root_dir)

    # Собираем список .cs файлов и сортируем его для детерминированного порядка
    cs_files = []
    for dirpath, dirnames, filenames in os.walk(root_dir):
        # Пропускаем служебные папки сборки, чтобы не тащить автогенерат
        dirnames[:] = [d for d in dirnames if d not in ("bin", "obj", ".vs", ".git")]
        for name in filenames:
            if name.lower().endswith(".cs") or name.lower().endswith(".xaml"):
                cs_files.append(os.path.join(dirpath, name))
    cs_files.sort()

    separator = "=" * 70

    with open(output_file, "w", encoding="utf-8") as out:
        out.write("Собранный код C#\n")
        out.write(f"Корень поиска: {root_dir}\n")
        out.write(f"Всего файлов: {len(cs_files)}\n\n")

        for path in cs_files:
            rel_path = os.path.relpath(path, root_dir)
            file_name = os.path.basename(path)

            # Заголовок блока: имя файла и относительный путь до него
            out.write(separator + "\n")
            out.write(f"ФАЙЛ: {file_name}\n")
            out.write(f"ПУТЬ: {rel_path}\n")
            out.write(separator + "\n\n")

            # Читаем содержимое; если файл не читается — пишем сообщение об ошибке,
            # не прерывая общий процесс сбора
            try:
                with open(path, "r", encoding="utf-8", errors="replace") as f:
                    content = f.read()
                out.write(content)
            except OSError as e:
                out.write(f"[не удалось прочитать файл: {e}]\n")

            # Пустая строка между блоками для читаемости
            out.write("\n\n")

    print(f"Готово: собрано {len(cs_files)} файлов -> {os.path.abspath(output_file)}")


if __name__ == "__main__":
    # Аргументы командной строки необязательны
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    dest = sys.argv[2] if len(sys.argv) > 2 else "all_cs_code.txt"
    collect_cs(root, dest)
